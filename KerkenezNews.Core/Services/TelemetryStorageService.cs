using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    /// <summary>
    /// Handles batched encrypted persistence of telemetry records to monthly framed binary files
    /// (%APPDATA%\Kerkenez\news\telemetry\events-yyyy-MM.knt).
    /// </summary>
    public sealed class TelemetryStorageService : IDisposable
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        private readonly TelemetryCryptoService _crypto;
        private readonly string _telemetryDir;
        private readonly IProgress<string>? _logger;
        private readonly SemaphoreSlim _ioSemaphore = new SemaphoreSlim(1, 1);
        private bool _disposed;

        public string TelemetryDirectoryPath => _telemetryDir;

        public TelemetryStorageService(
            TelemetryCryptoService crypto,
            string? telemetryDirectoryPath = null,
            IProgress<string>? logger = null)
        {
            _crypto = crypto ?? throw new ArgumentNullException(nameof(crypto));
            _telemetryDir = string.IsNullOrWhiteSpace(telemetryDirectoryPath)
                ? ConfigService.TelemetryDirectoryPath
                : telemetryDirectoryPath;
            _logger = logger;
        }

        public async Task<int> AppendBatchAsync(IReadOnlyList<TelemetryEvent> events, string appVersion, CancellationToken ct = default)
        {
            if (_disposed || events == null || events.Count == 0) return 0;

            byte[] frame = BuildEncryptedFrame(events, appVersion, out string filePath);
            if (frame.Length == 0) return 0;

            await _ioSemaphore.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                EnsureDirectoryExists();
                using var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, useAsync: true);
                await fs.WriteAsync(frame, ct).ConfigureAwait(false);
                await fs.FlushAsync(ct).ConfigureAwait(false);
                return events.Count;
            }
            finally
            {
                _ioSemaphore.Release();
            }
        }

        public int AppendBatchSync(IReadOnlyList<TelemetryEvent> events, string appVersion)
        {
            if (_disposed || events == null || events.Count == 0) return 0;

            byte[] frame = BuildEncryptedFrame(events, appVersion, out string filePath);
            if (frame.Length == 0) return 0;

            if (!_ioSemaphore.Wait(2000))
            {
                return 0;
            }

            try
            {
                EnsureDirectoryExists();
                using var fs = new FileStream(filePath, FileMode.Append, FileAccess.Write, FileShare.Read, 4096, useAsync: false);
                fs.Write(frame, 0, frame.Length);
                fs.Flush(flushToDisk: true);
                return events.Count;
            }
            finally
            {
                _ioSemaphore.Release();
            }
        }

        public IReadOnlyList<TelemetryBatchEnvelopePayload> ReadAllBatches(DateTime? sinceUtc = null, DateTime? untilUtc = null)
        {
            var result = new List<TelemetryBatchEnvelopePayload>();
            if (_disposed || !Directory.Exists(_telemetryDir)) return result;

            if (!_ioSemaphore.Wait(3000))
            {
                return result;
            }

            try
            {
                var files = Directory.GetFiles(_telemetryDir, "events-*.knt")
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

                foreach (string file in files)
                {
                    try
                    {
                        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        while (fs.Position < fs.Length)
                        {
                            if (!_crypto.TryReadNextFrame(fs, out var frame) || frame == null)
                            {
                                break;
                            }

                            var batch = JsonSerializer.Deserialize<TelemetryBatchEnvelopePayload>(frame.Utf8JsonPayload, JsonOptions);
                            if (batch == null) continue;

                            if (sinceUtc.HasValue || untilUtc.HasValue)
                            {
                                batch.Events = batch.Events.Where(e =>
                                    (!sinceUtc.HasValue || e.OccurredAtUtc >= sinceUtc.Value) &&
                                    (!untilUtc.HasValue || e.OccurredAtUtc <= untilUtc.Value)).ToList();
                                if (batch.Events.Count == 0) continue;
                            }

                            result.Add(batch);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger?.Report($"[TelemetryStorage] Error reading '{Path.GetFileName(file)}': {ex.Message}");
                    }
                }
            }
            finally
            {
                _ioSemaphore.Release();
            }

            return result;
        }

        public IReadOnlyList<TelemetryEvent> ReadAllEvents(DateTime? sinceUtc = null, DateTime? untilUtc = null)
        {
            var batches = ReadAllBatches(sinceUtc, untilUtc);
            var events = new List<TelemetryEvent>();
            foreach (var batch in batches)
            {
                if (batch.Events != null && batch.Events.Count > 0)
                {
                    events.AddRange(batch.Events);
                }
            }
            return events;
        }

        public TelemetryStorageStats GetStats()
        {
            var stats = new TelemetryStorageStats
            {
                HasKeyFile = File.Exists(_crypto.KeyFilePath)
            };

            if (_disposed || !Directory.Exists(_telemetryDir))
            {
                return stats;
            }

            if (!_ioSemaphore.Wait(2000))
            {
                return stats;
            }

            try
            {
                var files = Directory.GetFiles(_telemetryDir, "events-*.knt");
                stats.FileCount = files.Length;

                foreach (string file in files)
                {
                    try
                    {
                        var fi = new FileInfo(file);
                        stats.TotalBytes += fi.Length;

                        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                        while (TelemetryCryptoService.TryReadFrameHeader(fs, out var hdr))
                        {
                            stats.BatchCount++;
                            stats.RecordCount += hdr.RecordCount;
                        }
                    }
                    catch { }
                }
            }
            finally
            {
                _ioSemaphore.Release();
            }

            return stats;
        }

        public int PurgeExpiredFiles(int retentionDays)
        {
            if (_disposed || retentionDays <= 0 || !Directory.Exists(_telemetryDir)) return 0;

            if (!_ioSemaphore.Wait(2000)) return 0;

            int deleted = 0;
            try
            {
                DateTime cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
                foreach (string file in Directory.GetFiles(_telemetryDir, "events-*.knt"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    if (name.Length == "events-yyyy-MM".Length &&
                        name.StartsWith("events-", StringComparison.OrdinalIgnoreCase) &&
                        DateTime.TryParseExact(
                            name.Substring("events-".Length),
                            "yyyy-MM",
                            CultureInfo.InvariantCulture,
                            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                            out DateTime monthStart))
                    {
                        DateTime monthEnd = monthStart.AddMonths(1);
                        if (monthEnd < cutoffUtc)
                        {
                            try
                            {
                                File.Delete(file);
                                deleted++;
                            }
                            catch { }
                        }
                    }
                }
            }
            finally
            {
                _ioSemaphore.Release();
            }

            return deleted;
        }

        public void ClearAllData()
        {
            if (_disposed || !Directory.Exists(_telemetryDir)) return;

            if (!_ioSemaphore.Wait(2000)) return;
            try
            {
                foreach (string file in Directory.GetFiles(_telemetryDir, "events-*.knt"))
                {
                    try { File.Delete(file); } catch { }
                }
            }
            finally
            {
                _ioSemaphore.Release();
            }
        }

        private byte[] BuildEncryptedFrame(IReadOnlyList<TelemetryEvent> events, string appVersion, out string filePath)
        {
            DateTime nowUtc = DateTime.UtcNow;
            string monthKey = nowUtc.ToString("yyyy-MM", CultureInfo.InvariantCulture);
            filePath = Path.Combine(_telemetryDir, $"events-{monthKey}.knt");

            var envelope = new TelemetryBatchEnvelopePayload
            {
                SchemaVersion = TelemetrySchema.CurrentSchemaVersion,
                BatchId = Guid.NewGuid().ToString("N"),
                AppVersion = string.IsNullOrWhiteSpace(appVersion) ? "1.0.0" : appVersion,
                CreatedAtUtc = nowUtc,
                Events = events as List<TelemetryEvent> ?? events.ToList()
            };

            byte[] utf8Json = JsonSerializer.SerializeToUtf8Bytes(envelope, JsonOptions);
            long batchUnixMs = new DateTimeOffset(nowUtc).ToUnixTimeMilliseconds();
            return _crypto.EncryptBatchFrame(utf8Json, batchUnixMs, envelope.Events.Count);
        }

        private void EnsureDirectoryExists()
        {
            if (!Directory.Exists(_telemetryDir))
            {
                Directory.CreateDirectory(_telemetryDir);
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _ioSemaphore.Dispose();
        }
    }
}
