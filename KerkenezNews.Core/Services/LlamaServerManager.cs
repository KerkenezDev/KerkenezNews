using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace KerkenezNews.Services
{
    public class LlamaServerManager : IDisposable
    {
        private Process? _process;
        private bool _weStartedServer;
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);
        private static readonly HttpClient HttpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        private IntPtr _jobHandle = IntPtr.Zero;

        public bool IsRunning => _process != null && !_process.HasExited;
        public event Action<bool>? StateChanged;

        public LlamaServerManager()
        {
            InitializeJobObject();
            AppDomain.CurrentDomain.ProcessExit += (s, e) => Stop();
        }

        #region Windows Job Object (Guarantees OS-level kill on parent exit)

        private void InitializeJobObject()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                try
                {
                    _jobHandle = CreateJobObject(IntPtr.Zero, null!);
                    var info = new JOBOBJECT_BASIC_LIMIT_INFORMATION
                    {
                        LimitFlags = JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
                    };
                    var extendedInfo = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION
                    {
                        BasicLimitInformation = info
                    };

                    int length = Marshal.SizeOf(typeof(JOBOBJECT_EXTENDED_LIMIT_INFORMATION));
                    IntPtr extendedInfoPtr = Marshal.AllocHGlobal(length);
                    try
                    {
                        Marshal.StructureToPtr(extendedInfo, extendedInfoPtr, false);
                        SetInformationJobObject(_jobHandle, 9, extendedInfoPtr, (uint)length);
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(extendedInfoPtr);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[JobObject] Failed to initialize: {ex.Message}");
                }
            }
        }

        private void AssignToJob(Process process)
        {
            if (_jobHandle != IntPtr.Zero && !process.HasExited)
            {
                try
                {
                    AssignProcessToJobObject(_jobHandle, process.Handle);
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"[JobObject] Failed to assign process: {ex.Message}");
                }
            }
        }

        private const uint JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE = 0x2000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateJobObject(IntPtr lpJobAttributes, string lpName);

        [DllImport("kernel32.dll")]
        private static extern bool SetInformationJobObject(IntPtr hJob, int JobObjectInfoClass, IntPtr lpJobObjectInfo, uint cbJobObjectInfoLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AssignProcessToJobObject(IntPtr hJob, IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_BASIC_LIMIT_INFORMATION
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IO_COUNTERS
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION
        {
            public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation;
            public IO_COUNTERS IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryLimit;
            public UIntPtr PeakJobMemoryLimit;
        }

        #endregion

        public static string ResolveLlamaServerExecutable()
        {
            string[] directCandidates = new[]
            {
                "llama-server.exe",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "llama-server.exe")
            };

            foreach (var path in directCandidates)
            {
                if (File.Exists(path)) return Path.GetFullPath(path);
            }

            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string winGetDir = Path.Combine(localAppData, "Microsoft", "WinGet", "Packages");
                if (Directory.Exists(winGetDir))
                {
                    var matches = Directory.GetFiles(winGetDir, "llama-server.exe", SearchOption.AllDirectories);
                    if (matches.Length > 0)
                    {
                        return matches[0];
                    }
                }
            }
            catch { }

            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var folder in pathEnv.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    string candidate = Path.Combine(folder.Trim(), "llama-server.exe");
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch { }
            }

            return "llama-server.exe";
        }

        public static bool IsHealthPayloadReady(string? content)
        {
            if (string.IsNullOrWhiteSpace(content))
            {
                return true;
            }

            if (content.Contains("loading model", StringComparison.OrdinalIgnoreCase) ||
                content.Contains("\"status\":\"loading", StringComparison.OrdinalIgnoreCase) ||
                content.Contains("\"status\":\"error", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                using var doc = JsonDocument.Parse(content);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("status", out var statusProp) &&
                    statusProp.ValueKind == JsonValueKind.String)
                {
                    string status = statusProp.GetString() ?? string.Empty;
                    if (status.Contains("loading", StringComparison.OrdinalIgnoreCase) ||
                        status.Contains("error", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }
            catch
            {
                // Non-JSON 200 OK health payload (e.g. plain "ok") is treated as ready
            }

            return true;
        }

        public async Task<bool> IsServerReadyAsync(string host = "127.0.0.1", int port = 8080, CancellationToken ct = default)
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(3));

                using var resp = await HttpClient.GetAsync($"http://{host}:{port}/health", cts.Token).ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                {
                    return false;
                }

                string content = await resp.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                return IsHealthPayloadReady(content);
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> StartFromBundleAsync(
            string bundleDir,
            int port,
            bool cpuOnly,
            IProgress<string>? logger = null,
            CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                string dir = string.IsNullOrWhiteSpace(bundleDir)
                    ? ConfigService.SummarizationEngineFolder
                    : bundleDir;
                var bundle = SummarizationEngineInstallerService.TryReadBundle(dir);
                string host = !string.IsNullOrWhiteSpace(bundle?.DefaultHost) ? bundle.DefaultHost.Trim() : "127.0.0.1";
                int effectivePort = port > 0 && port <= 65535
                    ? port
                    : (bundle?.DefaultPort > 0 ? bundle.DefaultPort : SummarizationEngineInstallerService.DefaultPort);

                // Share port seamlessly with KerkenezMail or any already-running instance without taking ownership
                if (await IsServerReadyAsync(host, effectivePort, ct).ConfigureAwait(false))
                {
                    logger?.Report($"[KerkenezEngine] Reusing already running shared engine on {host}:{effectivePort}.");
                    StateChanged?.Invoke(true);
                    return true;
                }

                string binaryName = !string.IsNullOrWhiteSpace(bundle?.Binary) ? bundle.Binary : "llama-server.exe";
                string modelName = !string.IsNullOrWhiteSpace(bundle?.Model) ? bundle.Model : "model.gguf";
                string exePath = Path.Combine(dir, binaryName);
                string modelPath = Path.Combine(dir, modelName);

                if (!File.Exists(exePath) || !File.Exists(modelPath))
                {
                    logger?.Report($"[KerkenezEngine] Engine bundle is not installed or incomplete in '{dir}'.");
                    return false;
                }

                CleanupExitedProcess();

                var argTemplate = cpuOnly
                    ? (bundle?.CpuFallbackArgs != null && bundle.CpuFallbackArgs.Count > 0
                        ? bundle.CpuFallbackArgs
                        : BuildDefaultBundleArgs(cpuOnly: true))
                    : (bundle?.DefaultArgs != null && bundle.DefaultArgs.Count > 0
                        ? bundle.DefaultArgs
                        : BuildDefaultBundleArgs(cpuOnly: false));

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    WorkingDirectory = dir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                foreach (string rawArg in argTemplate)
                {
                    string resolved = rawArg
                        .Replace("{model}", modelPath, StringComparison.OrdinalIgnoreCase)
                        .Replace("{host}", host, StringComparison.OrdinalIgnoreCase)
                        .Replace("{port}", effectivePort.ToString(), StringComparison.OrdinalIgnoreCase);
                    psi.ArgumentList.Add(resolved);
                }

                logger?.Report($"[KerkenezEngine] Starting shared engine ({(cpuOnly ? "CPU Only" : "GPU / Auto CPU Fallback")}) on {host}:{effectivePort}...");

                return await LaunchAndWaitForReadyAsync(psi, host, effectivePort, "[KerkenezEngine]", logger, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Stop(logger);
                return false;
            }
            catch (Exception ex)
            {
                logger?.Report($"[KerkenezEngine] Failed to start engine: {ex.Message}");
                return false;
            }
            finally
            {
                _lock.Release();
            }
        }

        private static List<string> BuildDefaultBundleArgs(bool cpuOnly)
        {
            return new List<string>
            {
                "-m", "{model}",
                "--host", "{host}",
                "--port", "{port}",
                "-ngl", cpuOnly ? "0" : "99",
                "-c", "8192",
                "--parallel", "1",
                "--flash-attn", "on",
                "--cache-type-k", "q8_0",
                "--cache-type-v", "q8_0",
                "--reasoning", "off",
                "--no-webui",
                "-lv", "0"
            };
        }

        public async Task<bool> StartAsync(
            string modelPath,
            int port = 8080,
            int gpuLayers = 99,
            int contextSize = 8192,
            IProgress<string>? logger = null,
            CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                if (await IsServerReadyAsync("127.0.0.1", port, ct).ConfigureAwait(false))
                {
                    logger?.Report($"[llama.cpp] Reusing already running server on port {port}.");
                    StateChanged?.Invoke(true);
                    return true;
                }

                if (string.IsNullOrWhiteSpace(modelPath) || !File.Exists(modelPath))
                {
                    logger?.Report($"[llama.cpp] Model file does not exist: '{modelPath}'");
                    return false;
                }

                CleanupExitedProcess();

                string exe = ResolveLlamaServerExecutable();
                int ctx = contextSize > 0 ? contextSize : 8192;
                logger?.Report($"[llama.cpp] Starting llama-server: {exe}");

                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = $"-m \"{modelPath}\" --port {port} -ngl {gpuLayers} -c {ctx} --host 127.0.0.1 --parallel 1 -lv 0 --flash-attn on --cache-type-k q8_0 --cache-type-v q8_0 --reasoning off --no-webui",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                return await LaunchAndWaitForReadyAsync(psi, "127.0.0.1", port, "[llama.cpp]", logger, ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Stop(logger);
                return false;
            }
            catch (Exception ex)
            {
                logger?.Report($"[llama.cpp] Failed to start server: {ex.Message}");
                return false;
            }
            finally
            {
                _lock.Release();
            }
        }

        private void CleanupExitedProcess()
        {
            if (_process != null && _process.HasExited)
            {
                try { _process.Dispose(); } catch { }
                _process = null;
                _weStartedServer = false;
            }
        }

        private async Task<bool> LaunchAndWaitForReadyAsync(
            ProcessStartInfo psi,
            string host,
            int port,
            string logPrefix,
            IProgress<string>? logger,
            CancellationToken ct)
        {
            var proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.Exited += (s, e) => StateChanged?.Invoke(false);
            proc.OutputDataReceived += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                    logger?.Report($"[llama-server] {e.Data}");
            };
            proc.ErrorDataReceived += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(e.Data))
                    logger?.Report($"[llama-server] {e.Data}");
            };

            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            AssignToJob(proc);
            _process = proc;
            _weStartedServer = true;

            // Wait up to 45s for server to finish model load and report ready on /health
            for (int i = 0; i < 90; i++)
            {
                if (ct.IsCancellationRequested)
                {
                    Stop(logger);
                    return false;
                }

                if (proc.HasExited)
                {
                    logger?.Report($"{logPrefix} Server process exited prematurely with code {proc.ExitCode}.");
                    CleanupExitedProcess();
                    StateChanged?.Invoke(false);
                    return false;
                }

                if (await IsServerReadyAsync(host, port, ct).ConfigureAwait(false))
                {
                    logger?.Report($"{logPrefix} Server is ready on http://{host}:{port}!");
                    StateChanged?.Invoke(true);
                    return true;
                }

                await Task.Delay(500, ct).ConfigureAwait(false);
            }

            logger?.Report($"{logPrefix} Timed out waiting for server to be ready.");
            Stop(logger);
            return false;
        }

        public void Stop(IProgress<string>? logger = null)
        {
            try
            {
                if (_process != null && !_process.HasExited && _weStartedServer)
                {
                    logger?.Report("[llama.cpp] Stopping llama-server process...");
                    try
                    {
                        _process.Kill(true);
                        _process.WaitForExit(2000);
                    }
                    catch { }
                }
            }
            catch { }
            finally
            {
                _process?.Dispose();
                _process = null;
                _weStartedServer = false;
                StateChanged?.Invoke(false);
            }
        }

        public void Dispose()
        {
            Stop();
            if (_jobHandle != IntPtr.Zero)
            {
                CloseHandle(_jobHandle);
                _jobHandle = IntPtr.Zero;
            }
            _lock.Dispose();
        }
    }
}
