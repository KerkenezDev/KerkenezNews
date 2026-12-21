using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace KerkenezNews.Services
{
    public sealed class EngineSamplingPreset
    {
        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; }
    }

    public sealed class EngineBundleManifest
    {
        [JsonPropertyName("schema_version")]
        public int SchemaVersion { get; set; } = 1;

        [JsonPropertyName("repo")]
        public string Repo { get; set; } = SummarizationEngineInstallerService.RepoSlug;

        [JsonPropertyName("engine_version")]
        public string EngineVersion { get; set; } = string.Empty;

        [JsonPropertyName("upstream_llama_cpp_tag")]
        public string UpstreamLlamaCppTag { get; set; } = string.Empty;

        [JsonPropertyName("binary")]
        public string Binary { get; set; } = "llama-server.exe";

        [JsonPropertyName("binary_sha256")]
        public string? BinarySha256 { get; set; }

        [JsonPropertyName("binary_size_mb")]
        public double? BinarySizeMb { get; set; }

        [JsonPropertyName("model")]
        public string Model { get; set; } = "model.gguf";

        [JsonPropertyName("model_id")]
        public string ModelId { get; set; } = SummarizationEngineInstallerService.DefaultModelId;

        [JsonPropertyName("quant")]
        public string Quant { get; set; } = "IQ4_XS";

        [JsonPropertyName("model_sha256")]
        public string? ModelSha256 { get; set; }

        [JsonPropertyName("model_size_mb")]
        public double? ModelSizeMb { get; set; }

        [JsonPropertyName("health_endpoint")]
        public string HealthEndpoint { get; set; } = "/health";

        [JsonPropertyName("chat_endpoint")]
        public string ChatEndpoint { get; set; } = "/v1/chat/completions";

        [JsonPropertyName("default_host")]
        public string DefaultHost { get; set; } = "127.0.0.1";

        [JsonPropertyName("default_port")]
        public int DefaultPort { get; set; } = SummarizationEngineInstallerService.DefaultPort;

        [JsonPropertyName("default_args")]
        public List<string> DefaultArgs { get; set; } = new();

        [JsonPropertyName("cpu_fallback_args")]
        public List<string> CpuFallbackArgs { get; set; } = new();

        [JsonPropertyName("recommended_max_chars")]
        public Dictionary<string, int> RecommendedMaxChars { get; set; } = new(StringComparer.OrdinalIgnoreCase);

        [JsonPropertyName("recommended_sampling")]
        public Dictionary<string, EngineSamplingPreset> RecommendedSampling { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public sealed class EngineInstallStatus
    {
        public bool IsInstalled { get; init; }
        public string InstallDir { get; init; } = ConfigService.SummarizationEngineFolder;
        public string BinaryPath { get; init; } = string.Empty;
        public string ModelPath { get; init; } = string.Empty;
        public string InstalledVersion { get; init; } = string.Empty;
        public EngineBundleManifest? Bundle { get; init; }
    }

    public sealed class EngineUpdateCheckResult
    {
        public bool Success { get; init; }
        public bool IsInstalled { get; init; }
        public string InstalledVersion { get; init; } = string.Empty;
        public string LatestVersion { get; init; } = string.Empty;
        public string LatestTag { get; init; } = string.Empty;
        public bool UpdateAvailable { get; init; }
        public string ZipDownloadUrl { get; init; } = string.Empty;
        public string Sha256DownloadUrl { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
    }

    public sealed class EngineInstallResult
    {
        public bool Success { get; init; }
        public bool UpdatePendingLocked { get; init; }
        public string InstalledVersion { get; init; } = string.Empty;
        public string Message { get; init; } = string.Empty;
    }

    public static class SummarizationEngineInstallerService
    {
        public const string RepoSlug = "KerkenezDev/summarization-engine";
        public const string LatestReleaseApiUrl = "https://api.github.com/repos/KerkenezDev/summarization-engine/releases/latest";
        public const string ReleaseDownloadBaseUrl = "https://github.com/KerkenezDev/summarization-engine/releases/download";
        public const string ZipAssetFileName = "kerkenez-summarization-engine-win-x64.zip";
        public const string Sha256AssetFileName = "kerkenez-summarization-engine-win-x64.zip.sha256";
        public const string BundleFileName = "bundle.json";
        public const int DefaultPort = 18787;
        public const string DefaultModelId = "kerkenez-sum-qwen3-1.7b";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly HttpClient ApiHttpClient = CreateHttpClient(TimeSpan.FromSeconds(30));
        private static readonly HttpClient DownloadHttpClient = CreateHttpClient(Timeout.InfiniteTimeSpan);

        private static HttpClient CreateHttpClient(TimeSpan timeout)
        {
            var handler = new HttpClientHandler
            {
                AllowAutoRedirect = true,
                MaxAutomaticRedirections = 5
            };
            var client = new HttpClient(handler)
            {
                Timeout = timeout
            };
            client.DefaultRequestHeaders.UserAgent.Clear();
            client.DefaultRequestHeaders.UserAgent.Add(
                new ProductInfoHeaderValue("KerkenezNews", NormalizeVersion(ConfigService.GetCurrentVersion())));
            client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            return client;
        }

        public static EngineBundleManifest? TryReadBundle(string? bundleDir = null)
        {
            string dir = string.IsNullOrWhiteSpace(bundleDir) ? ConfigService.SummarizationEngineFolder : bundleDir;
            string bundlePath = Path.Combine(dir, BundleFileName);
            if (!File.Exists(bundlePath))
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(bundlePath, Encoding.UTF8);
                return JsonSerializer.Deserialize<EngineBundleManifest>(json, JsonOptions);
            }
            catch
            {
                return null;
            }
        }

        public static EngineInstallStatus GetStatus(string? bundleDir = null)
        {
            string dir = string.IsNullOrWhiteSpace(bundleDir) ? ConfigService.SummarizationEngineFolder : bundleDir;
            var bundle = TryReadBundle(dir);
            string binName = !string.IsNullOrWhiteSpace(bundle?.Binary) ? bundle.Binary : "llama-server.exe";
            string modelName = !string.IsNullOrWhiteSpace(bundle?.Model) ? bundle.Model : "model.gguf";
            string binPath = Path.Combine(dir, binName);
            string modelPath = Path.Combine(dir, modelName);

            bool isInstalled = bundle != null && File.Exists(binPath) && File.Exists(modelPath);
            string version = isInstalled ? NormalizeVersion(bundle?.EngineVersion) : string.Empty;

            return new EngineInstallStatus
            {
                IsInstalled = isInstalled,
                InstallDir = dir,
                BinaryPath = binPath,
                ModelPath = modelPath,
                InstalledVersion = version,
                Bundle = bundle
            };
        }

        public static (double Temperature, int MaxTokens) GetRecommendedSampling(
            string taskName,
            double fallbackTemperature,
            int fallbackMaxTokens,
            string? bundleDir = null)
        {
            var bundle = TryReadBundle(bundleDir);
            if (bundle?.RecommendedSampling != null &&
                bundle.RecommendedSampling.TryGetValue(taskName, out var preset) &&
                preset != null)
            {
                double temp = preset.Temperature >= 0.0 && preset.Temperature <= 2.0 ? preset.Temperature : fallbackTemperature;
                int maxTokens = preset.MaxTokens > 0 ? preset.MaxTokens : fallbackMaxTokens;
                return (temp, maxTokens);
            }

            return (fallbackTemperature, fallbackMaxTokens);
        }

        public static string? ParseExpectedSha256(string manifestContent, string expectedFileName = ZipAssetFileName)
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
                Encoding.ASCII.GetBytes(actualHex),
                Encoding.ASCII.GetBytes(expectedHex.Trim().ToLowerInvariant()));
        }

        public static bool IsValidSha256Hex(string? hex)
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

        public static bool IsNewerVersion(string? installedVersion, string? latestVersion)
        {
            string normInstalled = NormalizeVersion(installedVersion);
            string normLatest = NormalizeVersion(latestVersion);
            if (string.IsNullOrWhiteSpace(normLatest)) return false;
            if (string.IsNullOrWhiteSpace(normInstalled)) return true;
            if (string.Equals(normInstalled, normLatest, StringComparison.OrdinalIgnoreCase)) return false;

            string coreInstalled = normInstalled.Split('-', '+')[0];
            string coreLatest = normLatest.Split('-', '+')[0];

            if (Version.TryParse(EnsureThreePartVersion(coreInstalled), out var vInst) &&
                Version.TryParse(EnsureThreePartVersion(coreLatest), out var vLat))
            {
                if (vLat != vInst)
                {
                    return vLat > vInst;
                }
            }

            return !string.Equals(normInstalled, normLatest, StringComparison.OrdinalIgnoreCase);
        }

        public static string NormalizeVersion(string? v)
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

        private static string EnsureThreePartVersion(string v)
        {
            var parts = v.Split('.', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                1 => $"{parts[0]}.0.0",
                2 => $"{parts[0]}.{parts[1]}.0",
                _ => v
            };
        }

        private static async Task<HttpResponseMessage> SendHttpsGetAsync(
            HttpClient client,
            string url,
            HttpCompletionOption completionOption,
            CancellationToken ct)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Refusing non-HTTPS URL: {url}");
            }

            return await client.GetAsync(uri, completionOption, ct).ConfigureAwait(false);
        }

        public static async Task<EngineUpdateCheckResult> CheckForUpdateAsync(
            string? bundleDir = null,
            CancellationToken ct = default)
        {
            var status = GetStatus(bundleDir);

            try
            {
                using var resp = await SendHttpsGetAsync(
                    ApiHttpClient,
                    LatestReleaseApiUrl,
                    HttpCompletionOption.ResponseContentRead,
                    ct).ConfigureAwait(false);

                if (resp.StatusCode == HttpStatusCode.NotFound)
                {
                    return new EngineUpdateCheckResult
                    {
                        Success = false,
                        IsInstalled = status.IsInstalled,
                        InstalledVersion = status.InstalledVersion,
                        Message = $"No published release found for {RepoSlug} yet."
                    };
                }

                if (resp.StatusCode == HttpStatusCode.Forbidden)
                {
                    return new EngineUpdateCheckResult
                    {
                        Success = false,
                        IsInstalled = status.IsInstalled,
                        InstalledVersion = status.InstalledVersion,
                        Message = "GitHub API rate limit reached while checking for engine updates. Please try again later."
                    };
                }

                resp.EnsureSuccessStatusCode();
                string json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                using var doc = JsonDocument.Parse(json);

                string tagName = doc.RootElement.TryGetProperty("tag_name", out var tagProp)
                    ? (tagProp.GetString() ?? string.Empty).Trim()
                    : string.Empty;

                if (string.IsNullOrWhiteSpace(tagName))
                {
                    return new EngineUpdateCheckResult
                    {
                        Success = false,
                        IsInstalled = status.IsInstalled,
                        InstalledVersion = status.InstalledVersion,
                        Message = "Latest GitHub release metadata did not include a tag_name."
                    };
                }

                string latestVer = NormalizeVersion(tagName);
                string zipUrl = string.Empty;
                string shaUrl = string.Empty;

                if (doc.RootElement.TryGetProperty("assets", out var assetsProp) && assetsProp.ValueKind == JsonValueKind.Array)
                {
                    foreach (var asset in assetsProp.EnumerateArray())
                    {
                        string name = asset.TryGetProperty("name", out var np) ? (np.GetString() ?? string.Empty) : string.Empty;
                        string dl = asset.TryGetProperty("browser_download_url", out var up) ? (up.GetString() ?? string.Empty) : string.Empty;
                        if (string.Equals(name, ZipAssetFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            zipUrl = dl;
                        }
                        else if (string.Equals(name, Sha256AssetFileName, StringComparison.OrdinalIgnoreCase))
                        {
                            shaUrl = dl;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(zipUrl))
                {
                    zipUrl = $"{ReleaseDownloadBaseUrl}/{tagName}/{ZipAssetFileName}";
                }
                if (string.IsNullOrWhiteSpace(shaUrl))
                {
                    shaUrl = $"{ReleaseDownloadBaseUrl}/{tagName}/{Sha256AssetFileName}";
                }

                bool updateAvailable = !status.IsInstalled || IsNewerVersion(status.InstalledVersion, latestVer);
                string msg;
                if (!status.IsInstalled)
                {
                    msg = $"Kerkenez Engine v{latestVer} is available to install.";
                }
                else if (updateAvailable)
                {
                    msg = $"Update available: v{status.InstalledVersion} -> v{latestVer}.";
                }
                else
                {
                    msg = $"Kerkenez Engine is up to date (v{status.InstalledVersion}).";
                }

                return new EngineUpdateCheckResult
                {
                    Success = true,
                    IsInstalled = status.IsInstalled,
                    InstalledVersion = status.InstalledVersion,
                    LatestVersion = latestVer,
                    LatestTag = tagName,
                    UpdateAvailable = updateAvailable,
                    ZipDownloadUrl = zipUrl,
                    Sha256DownloadUrl = shaUrl,
                    Message = msg
                };
            }
            catch (OperationCanceledException)
            {
                return new EngineUpdateCheckResult
                {
                    Success = false,
                    IsInstalled = status.IsInstalled,
                    InstalledVersion = status.InstalledVersion,
                    Message = "Update check was cancelled."
                };
            }
            catch (Exception ex)
            {
                return new EngineUpdateCheckResult
                {
                    Success = false,
                    IsInstalled = status.IsInstalled,
                    InstalledVersion = status.InstalledVersion,
                    Message = $"Could not check for engine updates: {ex.Message}"
                };
            }
        }

        public static async Task<EngineInstallResult> InstallOrUpdateFromReleaseAsync(
            ConfigService? configService = null,
            LlamaServerManager? llamaManager = null,
            IProgress<string>? progress = null,
            string? bundleDir = null,
            CancellationToken ct = default)
        {
            string targetDir = string.IsNullOrWhiteSpace(bundleDir) ? ConfigService.SummarizationEngineFolder : bundleDir;
            string parentDir = Path.GetDirectoryName(targetDir) ?? Path.GetTempPath();
            string runToken = Guid.NewGuid().ToString("N").Substring(0, 8);
            string tempZipPath = Path.Combine(parentDir, $"SummarizationEngine.{runToken}.zip.tmp");
            string stagingDir = Path.Combine(parentDir, $"SummarizationEngine.staging.{runToken}");
            string backupDir = Path.Combine(parentDir, $"SummarizationEngine.backup.{runToken}");

            try
            {
                progress?.Report("Checking latest Kerkenez Summarization Engine release...");
                var check = await CheckForUpdateAsync(targetDir, ct).ConfigureAwait(false);
                if (!check.Success)
                {
                    return new EngineInstallResult
                    {
                        Success = false,
                        Message = check.Message
                    };
                }

                progress?.Report($"Fetching SHA-256 checksum for v{check.LatestVersion}...");
                string manifestText;
                using (var shaResp = await SendHttpsGetAsync(
                    ApiHttpClient,
                    check.Sha256DownloadUrl,
                    HttpCompletionOption.ResponseContentRead,
                    ct).ConfigureAwait(false))
                {
                    if (shaResp.StatusCode == HttpStatusCode.NotFound)
                    {
                        return new EngineInstallResult
                        {
                            Success = false,
                            Message = $"Release checksum ({Sha256AssetFileName}) was not found for {check.LatestTag}."
                        };
                    }
                    shaResp.EnsureSuccessStatusCode();
                    manifestText = await shaResp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                }

                string? expectedHash = ParseExpectedSha256(manifestText, ZipAssetFileName);
                if (string.IsNullOrWhiteSpace(expectedHash))
                {
                    return new EngineInstallResult
                    {
                        Success = false,
                        Message = $"Published checksum file ({Sha256AssetFileName}) was empty or malformed. Aborting download."
                    };
                }

                Directory.CreateDirectory(parentDir);

                progress?.Report($"Downloading Kerkenez Engine v{check.LatestVersion} (~1.0 GB)...");
                using (var zipResp = await SendHttpsGetAsync(
                    DownloadHttpClient,
                    check.ZipDownloadUrl,
                    HttpCompletionOption.ResponseHeadersRead,
                    ct).ConfigureAwait(false))
                {
                    if (zipResp.StatusCode == HttpStatusCode.NotFound)
                    {
                        return new EngineInstallResult
                        {
                            Success = false,
                            Message = $"Release archive ({ZipAssetFileName}) was not found for {check.LatestTag}."
                        };
                    }
                    zipResp.EnsureSuccessStatusCode();

                    long? totalBytes = zipResp.Content.Headers.ContentLength;
                    await using var remoteStream = await zipResp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                    await using var fs = new FileStream(tempZipPath, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true);

                    byte[] buffer = new byte[131072];
                    long downloaded = 0;
                    int lastPercent = -1;
                    var lastReportUtc = DateTime.UtcNow;

                    while (true)
                    {
                        int read = await remoteStream.ReadAsync(buffer, ct).ConfigureAwait(false);
                        if (read <= 0) break;

                        await fs.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                        downloaded += read;

                        if (totalBytes.HasValue && totalBytes.Value > 0)
                        {
                            int pct = (int)Math.Min(100, (downloaded * 100L) / totalBytes.Value);
                            if (pct != lastPercent && (DateTime.UtcNow - lastReportUtc).TotalMilliseconds >= 250 || pct == 100)
                            {
                                lastPercent = pct;
                                lastReportUtc = DateTime.UtcNow;
                                double dlMb = downloaded / (1024.0 * 1024.0);
                                double totMb = totalBytes.Value / (1024.0 * 1024.0);
                                progress?.Report($"Downloading Kerkenez Engine v{check.LatestVersion}: {dlMb:F1} / {totMb:F1} MB ({pct}%)...");
                            }
                        }
                        else if ((DateTime.UtcNow - lastReportUtc).TotalMilliseconds >= 500)
                        {
                            lastReportUtc = DateTime.UtcNow;
                            double dlMb = downloaded / (1024.0 * 1024.0);
                            progress?.Report($"Downloading Kerkenez Engine v{check.LatestVersion}: {dlMb:F1} MB...");
                        }
                    }
                }

                progress?.Report("Verifying SHA-256 checksum...");
                if (!VerifyFileSha256(tempZipPath, expectedHash))
                {
                    TryDeleteFile(tempZipPath);
                    return new EngineInstallResult
                    {
                        Success = false,
                        Message = "SHA-256 checksum verification failed for downloaded engine bundle. The unverified file was deleted."
                    };
                }

                progress?.Report("Extracting verified bundle to staging directory...");
                ExtractZipSafely(tempZipPath, stagingDir);

                string payloadRoot = ResolveExtractedPayloadRoot(stagingDir);
                var extractedStatus = GetStatus(payloadRoot);
                if (!extractedStatus.IsInstalled)
                {
                    return new EngineInstallResult
                    {
                        Success = false,
                        Message = "Extracted archive is missing bundle.json, llama-server.exe, or model.gguf."
                    };
                }

                // Stop any engine process owned by this app before swapping directory
                progress?.Report("Installing engine into shared Kerkenez directory...");
                llamaManager?.Stop(progress);

                try
                {
                    SwapDirectoryAtomically(payloadRoot, targetDir, backupDir);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    return new EngineInstallResult
                    {
                        Success = false,
                        UpdatePendingLocked = true,
                        Message = "The shared Summarization Engine is currently in use (for example by KerkenezMail or another running instance). Stop the active engine and retry."
                    };
                }

                if (configService != null)
                {
                    configService.Settings.AiBackend = "KerkenezEngine";
                    configService.SaveConfig();
                }

                string installedVer = !string.IsNullOrWhiteSpace(extractedStatus.InstalledVersion)
                    ? extractedStatus.InstalledVersion
                    : check.LatestVersion;

                return new EngineInstallResult
                {
                    Success = true,
                    InstalledVersion = installedVer,
                    Message = $"Verified (SHA-256) and installed Kerkenez Engine v{installedVer} to {targetDir}."
                };
            }
            catch (OperationCanceledException)
            {
                return new EngineInstallResult
                {
                    Success = false,
                    Message = "Engine installation was cancelled."
                };
            }
            catch (Exception ex)
            {
                return new EngineInstallResult
                {
                    Success = false,
                    Message = $"Failed to install Kerkenez Engine: {ex.Message}"
                };
            }
            finally
            {
                TryDeleteFile(tempZipPath);
                TryDeleteDirectory(stagingDir);
                TryDeleteDirectory(backupDir);
            }
        }

        public static void ExtractZipSafely(string zipPath, string destinationDir)
        {
            if (Directory.Exists(destinationDir))
            {
                Directory.Delete(destinationDir, recursive: true);
            }
            Directory.CreateDirectory(destinationDir);

            string fullDestRoot = Path.GetFullPath(destinationDir)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                + Path.DirectorySeparatorChar;

            using var archive = ZipFile.OpenRead(zipPath);
            foreach (var entry in archive.Entries)
            {
                string destPath = Path.GetFullPath(Path.Combine(destinationDir, entry.FullName));
                if (!destPath.StartsWith(fullDestRoot, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"Refusing unsafe archive entry outside target directory: {entry.FullName}");
                }

                if (string.IsNullOrEmpty(entry.Name))
                {
                    Directory.CreateDirectory(destPath);
                    continue;
                }

                string? entryDir = Path.GetDirectoryName(destPath);
                if (!string.IsNullOrEmpty(entryDir))
                {
                    Directory.CreateDirectory(entryDir);
                }

                entry.ExtractToFile(destPath, overwrite: true);
            }
        }

        public static string ResolveExtractedPayloadRoot(string stagingDir)
        {
            if (File.Exists(Path.Combine(stagingDir, BundleFileName)))
            {
                return stagingDir;
            }

            var subDirs = Directory.GetDirectories(stagingDir);
            if (subDirs.Length == 1 && File.Exists(Path.Combine(subDirs[0], BundleFileName)))
            {
                return subDirs[0];
            }

            return stagingDir;
        }

        public static void SwapDirectoryAtomically(string sourceDir, string targetDir, string backupDir)
        {
            TryDeleteDirectory(backupDir);

            bool hadExisting = Directory.Exists(targetDir);
            if (hadExisting)
            {
                Directory.Move(targetDir, backupDir);
            }

            try
            {
                Directory.Move(sourceDir, targetDir);
            }
            catch
            {
                if (hadExisting && !Directory.Exists(targetDir) && Directory.Exists(backupDir))
                {
                    try { Directory.Move(backupDir, targetDir); } catch { }
                }
                throw;
            }

            TryDeleteDirectory(backupDir);
        }

        private static void TryDeleteFile(string path)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path)) Directory.Delete(path, recursive: true);
            }
            catch { }
        }
    }
}
