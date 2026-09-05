using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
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

        public async Task<bool> IsServerReadyAsync(string host = "127.0.0.1", int port = 8080, CancellationToken ct = default)
        {
            try
            {
                var resp = await HttpClient.GetAsync($"http://{host}:{port}/health", ct);
                return resp.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> StartAsync(
            string modelPath,
            int port = 8080,
            int gpuLayers = 99,
            int contextSize = 8192,
            IProgress<string>? logger = null,
            CancellationToken ct = default)
        {
            await _lock.WaitAsync(ct);
            try
            {
                if (await IsServerReadyAsync("127.0.0.1", port, ct))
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

                string exe = ResolveLlamaServerExecutable();
                logger?.Report($"[llama.cpp] Starting llama-server: {exe}");

                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = $"-m \"{modelPath}\" --port {port} -ngl {gpuLayers} -c {contextSize} --host 127.0.0.1",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };

                _process = new Process { StartInfo = psi, EnableRaisingEvents = true };
                _process.Exited += (s, e) => StateChanged?.Invoke(false);
                _process.OutputDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                        logger?.Report($"[llama-server] {e.Data}");
                };
                _process.ErrorDataReceived += (s, e) =>
                {
                    if (!string.IsNullOrWhiteSpace(e.Data))
                        logger?.Report($"[llama-server] {e.Data}");
                };

                _process.Start();
                _process.BeginOutputReadLine();
                _process.BeginErrorReadLine();

                AssignToJob(_process);
                _weStartedServer = true;

                // Wait up to 30s for server to become ready
                for (int i = 0; i < 60; i++)
                {
                    if (ct.IsCancellationRequested) break;
                    if (_process.HasExited)
                    {
                        logger?.Report($"[llama.cpp] Server process exited prematurely with code {_process.ExitCode}.");
                        StateChanged?.Invoke(false);
                        return false;
                    }

                    if (await IsServerReadyAsync("127.0.0.1", port, ct))
                    {
                        logger?.Report($"[llama.cpp] Server is ready on port {port}!");
                        StateChanged?.Invoke(true);
                        return true;
                    }

                    await Task.Delay(500, ct);
                }

                logger?.Report("[llama.cpp] Timed out waiting for server to be ready.");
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
