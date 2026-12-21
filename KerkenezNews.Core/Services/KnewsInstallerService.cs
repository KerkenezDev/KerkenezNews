using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace KerkenezNews.Services
{
    public sealed class KnewsInstallInfo
    {
        public bool IsBinaryPresent { get; init; }
        public string InstalledVersion { get; init; } = string.Empty;
        public string AppVersion { get; init; } = string.Empty;
        public bool NeedsUpdate { get; init; }
        public bool IsOnUserPath { get; init; }
        public bool IsUpdatePendingLocked { get; init; }
        public string BinaryPath { get; init; } = ConfigService.KnewsExePath;
    }

    public sealed class KnewsInstallResult
    {
        public bool Success { get; init; }
        public bool UpdatePendingLocked { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    public static class KnewsInstallerService
    {
        public const string ReleaseDownloadBaseUrl = "https://github.com/KerkenezDev/KerkenezNews/releases/download";
        public const string CliExeFileName = "knews.exe";
        public const string CliSha256FileName = "knews.exe.sha256";

        private static bool _lastUpdateLocked;
        private static readonly HttpClient SharedHttpClient = CreateHttpClient();

        private const int HWND_BROADCAST = 0xffff;
        private const uint WM_SETTINGCHANGE = 0x001A;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd,
            uint Msg,
            UIntPtr wParam,
            string lParam,
            uint fuFlags,
            uint uTimeout,
            out UIntPtr lpdwResult);

        private static HttpClient CreateHttpClient()
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 5
            };
            var client = new HttpClient(handler)
            {
                Timeout = TimeSpan.FromSeconds(60)
            };
            client.DefaultRequestHeaders.UserAgent.Clear();
            client.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("KerkenezNews", NormalizeVersion(ConfigService.GetCurrentVersion())));
            return client;
        }

        public static string BuildReleaseAssetUrl(string version, string assetFileName)
        {
            string norm = NormalizeVersion(version);
            if (string.IsNullOrWhiteSpace(norm))
            {
                norm = "1.2.0";
            }
            return $"{ReleaseDownloadBaseUrl}/v{norm}/{assetFileName}";
        }

        public static KnewsInstallInfo GetStatus(ConfigService? configService = null)
        {
            string savedVer = configService?.Settings.InstalledKnewsVersion ?? string.Empty;
            string binPath = ConfigService.KnewsExePath;
            bool exists = File.Exists(binPath);
            string appVer = NormalizeVersion(ConfigService.GetCurrentVersion());
            string installedVer = exists ? NormalizeVersion(ReadBinaryVersion(binPath, savedVer)) : string.Empty;
            bool needsUpdate = !exists ||
                !string.Equals(installedVer, appVer, StringComparison.OrdinalIgnoreCase);

            return new KnewsInstallInfo
            {
                IsBinaryPresent = exists,
                InstalledVersion = installedVer,
                AppVersion = appVer,
                NeedsUpdate = needsUpdate,
                IsOnUserPath = IsBinFolderOnUserPath(),
                IsUpdatePendingLocked = _lastUpdateLocked,
                BinaryPath = binPath
            };
        }

        /// <summary>
        /// Parses a SHA-256 checksum manifest (e.g. "&lt;hex&gt;  knews.exe", "&lt;hex&gt; *knews.exe", or bare "&lt;hex&gt;")
        /// and returns the normalized lowercase 64-character hex digest, or null if malformed or mismatched filename.
        /// </summary>
        public static string? ParseExpectedSha256(string manifestContent, string expectedFileName = CliExeFileName)
        {
            if (string.IsNullOrWhiteSpace(manifestContent))
            {
                return null;
            }

            foreach (string rawLine in manifestContent.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal))
                {
                    continue;
                }

                string[] parts = line.Split(new[] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                string hashCandidate = parts[0].Trim();
                if (!IsValidSha256Hex(hashCandidate))
                {
                    continue;
                }

                if (parts.Length == 2)
                {
                    string fileToken = parts[1].Trim().TrimStart('*');
                    string fileName = Path.GetFileName(fileToken);
                    if (!string.IsNullOrEmpty(fileName) &&
                        !string.Equals(fileName, expectedFileName, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                }

                return hashCandidate.ToLowerInvariant();
            }

            return null;
        }

        public static bool VerifyFileSha256(string filePath, string expectedHex)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath) || !IsValidSha256Hex(expectedHex))
            {
                return false;
            }

            using var fs = File.OpenRead(filePath);
            byte[] actualBytes = SHA256.HashData(fs);
            string actualHex = Convert.ToHexString(actualBytes).ToLowerInvariant();
            return CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.ASCII.GetBytes(actualHex),
                System.Text.Encoding.ASCII.GetBytes(expectedHex.Trim().ToLowerInvariant()));
        }

        private static bool IsValidSha256Hex(string? hex)
        {
            if (string.IsNullOrWhiteSpace(hex)) return false;
            string s = hex.Trim();
            if (s.Length != 64) return false;
            foreach (char c in s)
            {
                bool isHex = (c >= '0' && c <= '9') ||
                             (c >= 'a' && c <= 'f') ||
                             (c >= 'A' && c <= 'F');
                if (!isHex) return false;
            }
            return true;
        }

        private static async Task<HttpResponseMessage> SendHttpsGetAsync(
            string url,
            HttpCompletionOption completionOption,
            CancellationToken ct)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Refusing non-HTTPS download URL: {url}");
            }

            return await SharedHttpClient.GetAsync(uri, completionOption, ct).ConfigureAwait(false);
        }

        public static async Task<KnewsInstallResult> InstallOrUpdateFromReleaseAsync(
            ConfigService? configService = null,
            IProgress<string>? progress = null,
            CancellationToken ct = default)
        {
            string appVer = NormalizeVersion(ConfigService.GetCurrentVersion());
            if (string.IsNullOrWhiteSpace(appVer)) appVer = "1.2.0";

            string shaUrl = BuildReleaseAssetUrl(appVer, CliSha256FileName);
            string exeUrl = BuildReleaseAssetUrl(appVer, CliExeFileName);
            string binDir = ConfigService.SuiteCliBinFolder;
            string targetExe = ConfigService.KnewsExePath;
            string tempExe = targetExe + ".tmp";

            try
            {
                progress?.Report($"Fetching SHA-256 checksum for v{appVer}...");
                string manifestText;
                using (var shaResp = await SendHttpsGetAsync(shaUrl, HttpCompletionOption.ResponseContentRead, ct).ConfigureAwait(false))
                {
                    if (shaResp.StatusCode == HttpStatusCode.NotFound)
                    {
                        return new KnewsInstallResult
                        {
                            Success = false,
                            Message = $"Release checksum ({CliSha256FileName}) was not found for v{appVer} at {shaUrl}."
                        };
                    }
                    shaResp.EnsureSuccessStatusCode();
                    manifestText = await shaResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                }

                string? expectedHash = ParseExpectedSha256(manifestText, CliExeFileName);
                if (string.IsNullOrWhiteSpace(expectedHash))
                {
                    return new KnewsInstallResult
                    {
                        Success = false,
                        Message = $"Published checksum file ({CliSha256FileName}) was empty or malformed. Aborting download."
                    };
                }

                progress?.Report($"Downloading {CliExeFileName} (v{appVer})...");
                Directory.CreateDirectory(binDir);

                using (var exeResp = await SendHttpsGetAsync(exeUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
                {
                    if (exeResp.StatusCode == HttpStatusCode.NotFound)
                    {
                        return new KnewsInstallResult
                        {
                            Success = false,
                            Message = $"Release binary ({CliExeFileName}) was not found for v{appVer} at {exeUrl}."
                        };
                    }
                    exeResp.EnsureSuccessStatusCode();

                    await using var remoteStream = await exeResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    await using var fs = new FileStream(tempExe, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    await remoteStream.CopyToAsync(fs, ct).ConfigureAwait(false);
                }

                progress?.Report("Verifying SHA-256 checksum...");
                if (!VerifyFileSha256(tempExe, expectedHash))
                {
                    TryDeleteFile(tempExe);
                    return new KnewsInstallResult
                    {
                        Success = false,
                        Message = "SHA-256 checksum verification failed for downloaded knews.exe. The unverified file was deleted."
                    };
                }

                try
                {
                    File.Move(tempExe, targetExe, overwrite: true);
                    _lastUpdateLocked = false;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    TryDeleteFile(tempExe);
                    _lastUpdateLocked = true;
                    return new KnewsInstallResult
                    {
                        Success = false,
                        UpdatePendingLocked = true,
                        Message = "knews.exe is currently in use by a running agent or background worker. Wait a moment and retry."
                    };
                }

                if (configService != null)
                {
                    configService.Settings.InstalledKnewsVersion = appVer;
                    configService.SaveConfig(notify: false);
                }

                var pathResult = AddBinFolderToUserPath();
                string pathNote = pathResult.Success ? " Added bin folder to User PATH." : string.Empty;

                return new KnewsInstallResult
                {
                    Success = true,
                    Message = $"Verified (SHA-256) and installed knews v{appVer} to {targetExe}.{pathNote}"
                };
            }
            catch (OperationCanceledException)
            {
                TryDeleteFile(tempExe);
                return new KnewsInstallResult
                {
                    Success = false,
                    Message = "CLI download was cancelled."
                };
            }
            catch (Exception ex)
            {
                TryDeleteFile(tempExe);
                return new KnewsInstallResult
                {
                    Success = false,
                    Message = $"Failed to download/verify knews.exe: {ex.Message}"
                };
            }
        }

        public static KnewsInstallResult AddBinFolderToUserPath()
        {
            try
            {
                using var envKey = Registry.CurrentUser.OpenSubKey("Environment", writable: true)
                    ?? Registry.CurrentUser.CreateSubKey("Environment", writable: true);
                if (envKey == null)
                {
                    return new KnewsInstallResult
                    {
                        Success = false,
                        Message = "Could not open HKCU\\Environment registry key."
                    };
                }

                string binFolder = ConfigService.SuiteCliBinFolder;
                string normalizedTarget = NormalizeDirPath(binFolder);
                string rawPath = envKey.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? string.Empty;
                var entries = SplitPathEntries(rawPath);

                if (entries.Any(e => string.Equals(NormalizeDirPath(e), normalizedTarget, StringComparison.OrdinalIgnoreCase)))
                {
                    return new KnewsInstallResult
                    {
                        Success = true,
                        Message = "Suite bin folder is already on User PATH."
                    };
                }

                entries.Add(binFolder);
                string updated = string.Join(";", entries);
                RegistryValueKind kind = rawPath.Contains('%') ? RegistryValueKind.ExpandString : RegistryValueKind.String;
                envKey.SetValue("Path", updated, kind);
                BroadcastEnvironmentChanged();

                return new KnewsInstallResult
                {
                    Success = true,
                    Message = $"Added {binFolder} to User PATH."
                };
            }
            catch (Exception ex)
            {
                return new KnewsInstallResult
                {
                    Success = false,
                    Message = $"Failed to update User PATH: {ex.Message}"
                };
            }
        }

        public static KnewsInstallResult RemoveBinFolderFromUserPath()
        {
            try
            {
                using var envKey = Registry.CurrentUser.OpenSubKey("Environment", writable: true);
                if (envKey == null)
                {
                    return new KnewsInstallResult { Success = true, Message = "No HKCU\\Environment key to update." };
                }

                string rawPath = envKey.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string ?? string.Empty;
                if (string.IsNullOrWhiteSpace(rawPath))
                {
                    return new KnewsInstallResult { Success = true, Message = "User PATH is empty." };
                }

                string normalizedTarget = NormalizeDirPath(ConfigService.SuiteCliBinFolder);
                var entries = SplitPathEntries(rawPath);
                int before = entries.Count;
                entries = entries.Where(e => !string.Equals(NormalizeDirPath(e), normalizedTarget, StringComparison.OrdinalIgnoreCase)).ToList();

                if (entries.Count == before)
                {
                    return new KnewsInstallResult { Success = true, Message = "Suite bin folder was not present in User PATH." };
                }

                string updated = string.Join(";", entries);
                RegistryValueKind kind = rawPath.Contains('%') ? RegistryValueKind.ExpandString : RegistryValueKind.String;
                envKey.SetValue("Path", updated, kind);
                BroadcastEnvironmentChanged();

                return new KnewsInstallResult
                {
                    Success = true,
                    Message = "Removed empty suite bin folder from User PATH."
                };
            }
            catch (Exception ex)
            {
                return new KnewsInstallResult
                {
                    Success = false,
                    Message = $"Failed to remove suite bin folder from User PATH: {ex.Message}"
                };
            }
        }

        public static KnewsInstallResult Uninstall(ConfigService? configService = null, bool removePathIfEmpty = true)
        {
            string binDir = ConfigService.SuiteCliBinFolder;
            string targetExe = ConfigService.KnewsExePath;

            try
            {
                if (File.Exists(targetExe))
                {
                    try
                    {
                        File.Delete(targetExe);
                        _lastUpdateLocked = false;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        return new KnewsInstallResult
                        {
                            Success = false,
                            UpdatePendingLocked = true,
                            Message = "knews.exe is currently locked by a running agent or background process."
                        };
                    }
                }

                TryDeleteFile(targetExe + ".tmp");

                if (configService != null)
                {
                    configService.Settings.InstalledKnewsVersion = string.Empty;
                    configService.SaveConfig(notify: false);
                }

                if (removePathIfEmpty && Directory.Exists(binDir))
                {
                    bool isEmpty = !Directory.EnumerateFileSystemEntries(binDir).Any();
                    if (isEmpty)
                    {
                        var pathRes = RemoveBinFolderFromUserPath();
                        try { Directory.Delete(binDir, recursive: false); } catch { }
                        return new KnewsInstallResult
                        {
                            Success = true,
                            Message = pathRes.Success
                                ? "Removed knews.exe and cleaned up empty bin folder and User PATH entry."
                                : $"Removed knews.exe and empty bin folder, but PATH cleanup reported: {pathRes.Message}"
                        };
                    }

                    return new KnewsInstallResult
                    {
                        Success = true,
                        Message = "Removed knews.exe. User PATH was preserved because other Kerkenez suite tools remain in the bin folder."
                    };
                }

                return new KnewsInstallResult
                {
                    Success = true,
                    Message = "Removed knews.exe cleanly."
                };
            }
            catch (Exception ex)
            {
                return new KnewsInstallResult
                {
                    Success = false,
                    Message = $"Failed to uninstall knews.exe: {ex.Message}"
                };
            }
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch { }
        }

        private static string ReadBinaryVersion(string exePath, string fallback)
        {
            try
            {
                var fvi = FileVersionInfo.GetVersionInfo(exePath);
                string? ver = !string.IsNullOrWhiteSpace(fvi.ProductVersion) ? fvi.ProductVersion : fvi.FileVersion;
                if (!string.IsNullOrWhiteSpace(ver))
                {
                    int plusIdx = ver.IndexOf('+');
                    return (plusIdx > 0 ? ver.Substring(0, plusIdx) : ver).Trim();
                }
            }
            catch { }
            return fallback ?? string.Empty;
        }

        private static string NormalizeVersion(string? v)
        {
            if (string.IsNullOrWhiteSpace(v)) return string.Empty;
            string clean = v.Trim().TrimStart('v', 'V');
            var parts = clean.Split('.');
            if (parts.Length == 4 && parts[3] == "0")
            {
                return $"{parts[0]}.{parts[1]}.{parts[2]}";
            }
            return clean;
        }

        public static bool IsBinFolderOnUserPath()
        {
            try
            {
                using var envKey = Registry.CurrentUser.OpenSubKey("Environment", writable: false);
                string? rawPath = envKey?.GetValue("Path", "", RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                if (string.IsNullOrWhiteSpace(rawPath)) return false;

                string expected = NormalizeDirPath(ConfigService.SuiteCliBinFolder);
                return SplitPathEntries(rawPath).Any(p => string.Equals(NormalizeDirPath(p), expected, StringComparison.OrdinalIgnoreCase));
            }
            catch
            {
                return false;
            }
        }

        private static List<string> SplitPathEntries(string rawPath)
        {
            return rawPath
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .ToList();
        }

        private static string NormalizeDirPath(string path)
        {
            try
            {
                string expanded = Environment.ExpandEnvironmentVariables(path).Trim().Trim('"');
                return Path.GetFullPath(expanded).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return path.Trim().Trim('"').TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
        }

        private static void BroadcastEnvironmentChanged()
        {
            try
            {
                SendMessageTimeout(
                    (IntPtr)HWND_BROADCAST,
                    WM_SETTINGCHANGE,
                    UIntPtr.Zero,
                    "Environment",
                    SMTO_ABORTIFHUNG,
                    2000,
                    out _);
            }
            catch { }
        }
    }
}
