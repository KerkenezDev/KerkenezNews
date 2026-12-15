using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace KerkenezNews.Services
{
    public readonly record struct TelemetryFrameHeader(
        byte Version,
        byte Flags,
        ulong KeyIdHash,
        long BatchUnixMs,
        int RecordCount,
        int CiphertextLength);

    public sealed class DecryptedTelemetryFrame
    {
        public long BatchUnixMs { get; init; }
        public int RecordCount { get; init; }
        public bool WasCompressed { get; init; }
        public byte[] Utf8JsonPayload { get; init; } = Array.Empty<byte>();
    }

    /// <summary>
    /// Envelope encryption for local telemetry:
    /// - Generates a 256-bit AES-GCM data key + 64-bit key ID once, protected via Windows DPAPI (CurrentUser) in telemetry.key.
    /// - Encrypts each batched payload with AES-256-GCM (12-byte nonce, 16-byte tag, optional GZip, and 30-byte authenticated AAD).
    /// </summary>
    public sealed class TelemetryCryptoService : IDisposable
    {
        public const int HeaderSize = 58;
        private const int KeyFilePlainSize = 41; // 1B version + 8B keyId + 32B aes256Key
        private const byte KeyFileVersion = 0x01;
        private const byte FrameVersion = 0x01;
        private const byte FlagGzip = 0x01;
        private const int NonceSize = 12;
        private const int TagSize = 16;
        private const int KeyIdSize = 8;
        private const int AesKeySize = 32;
        private const int AadSize = 30;
        private const int GzipThresholdBytes = 256;
        private const int MaxCiphertextBytes = 16 * 1024 * 1024;
        private const int MaxDecompressedBytes = 32 * 1024 * 1024;

        private static readonly byte[] MagicBytes = "KNT1"u8.ToArray();
        private static readonly byte[] DpapiEntropy = "KerkenezNews.Telemetry.MasterKey.v1"u8.ToArray();

        private readonly string _keyFilePath;
        private readonly IProgress<string>? _logger;
        private readonly object _keyLock = new object();

        private byte[] _aesKey = Array.Empty<byte>();
        private byte[] _keyId = Array.Empty<byte>();
        private bool _keyLoaded;
        private bool _disposed;

        public string KeyFilePath => _keyFilePath;
        public bool IsAvailable { get; private set; }

        public TelemetryCryptoService(string? keyFilePath = null, IProgress<string>? logger = null)
        {
            _keyFilePath = string.IsNullOrWhiteSpace(keyFilePath)
                ? ConfigService.TelemetryKeyFilePath
                : keyFilePath;
            _logger = logger;
            EnsureKeyLoaded();
        }

        public bool EnsureKeyLoaded()
        {
            lock (_keyLock)
            {
                if (_disposed) return false;
                if (_keyLoaded && _aesKey.Length == AesKeySize && _keyId.Length == KeyIdSize)
                {
                    return true;
                }

                try
                {
                    string? dir = Path.GetDirectoryName(_keyFilePath);
                    if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    {
                        Directory.CreateDirectory(dir);
                    }

                    if (File.Exists(_keyFilePath))
                    {
                        if (TryLoadExistingKey())
                        {
                            _keyLoaded = true;
                            IsAvailable = true;
                            return true;
                        }

                        // Existing file was invalid/corrupt (cryptographic failure or malformed structure): quarantine and rotate.
                        if (!IsAvailable && !File.Exists(_keyFilePath))
                        {
                            // Quarantine succeeded; proceed to generate a fresh key below.
                        }
                        else if (!IsAvailable)
                        {
                            // Transient IO error or quarantine did not remove file: do NOT overwrite existing key.
                            return false;
                        }
                    }

                    if (TryCreateAndPersistNewKey())
                    {
                        _keyLoaded = true;
                        IsAvailable = true;
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    _logger?.Report($"[TelemetryCrypto] Key initialization error: {ex.Message}");
                }

                IsAvailable = false;
                return false;
            }
        }

        private bool TryLoadExistingKey()
        {
            byte[]? protectedBytes = null;
            byte[]? plainBytes = null;
            try
            {
                protectedBytes = File.ReadAllBytes(_keyFilePath);
                plainBytes = ProtectedData.Unprotect(protectedBytes, DpapiEntropy, DataProtectionScope.CurrentUser);

                if (plainBytes.Length != KeyFilePlainSize || plainBytes[0] != KeyFileVersion)
                {
                    _logger?.Report("[TelemetryCrypto] Invalid telemetry.key format/version; quarantining.");
                    QuarantineCorruptKeyFile();
                    return false;
                }

                _keyId = new byte[KeyIdSize];
                _aesKey = new byte[AesKeySize];
                Buffer.BlockCopy(plainBytes, 1, _keyId, 0, KeyIdSize);
                Buffer.BlockCopy(plainBytes, 1 + KeyIdSize, _aesKey, 0, AesKeySize);
                return true;
            }
            catch (CryptographicException ex)
            {
                _logger?.Report($"[TelemetryCrypto] Failed to unprotect telemetry.key ({ex.Message}); quarantining.");
                QuarantineCorruptKeyFile();
                return false;
            }
            catch (IOException ex)
            {
                _logger?.Report($"[TelemetryCrypto] Transient I/O error reading telemetry.key: {ex.Message}");
                IsAvailable = false;
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger?.Report($"[TelemetryCrypto] Access denied reading telemetry.key: {ex.Message}");
                IsAvailable = false;
                return false;
            }
            finally
            {
                if (plainBytes != null) CryptographicOperations.ZeroMemory(plainBytes);
            }
        }

        private void QuarantineCorruptKeyFile()
        {
            try
            {
                if (!File.Exists(_keyFilePath)) return;
                string stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
                string corruptPath = $"{_keyFilePath}.corrupt.{stamp}";
                int suffix = 1;
                while (File.Exists(corruptPath))
                {
                    corruptPath = $"{_keyFilePath}.corrupt.{stamp}.{suffix++}";
                }
                File.Move(_keyFilePath, corruptPath, overwrite: false);
                IsAvailable = false;
            }
            catch (Exception ex)
            {
                _logger?.Report($"[TelemetryCrypto] Failed to quarantine corrupt key file: {ex.Message}");
                IsAvailable = false;
            }
        }

        private bool TryCreateAndPersistNewKey()
        {
            byte[] plain = new byte[KeyFilePlainSize];
            byte[] keyId = new byte[KeyIdSize];
            byte[] aesKey = new byte[AesKeySize];
            string tmpPath = $"{_keyFilePath}.tmp.{Guid.NewGuid():N}";

            try
            {
                RandomNumberGenerator.Fill(keyId);
                RandomNumberGenerator.Fill(aesKey);

                plain[0] = KeyFileVersion;
                Buffer.BlockCopy(keyId, 0, plain, 1, KeyIdSize);
                Buffer.BlockCopy(aesKey, 0, plain, 1 + KeyIdSize, AesKeySize);

                byte[] protectedBytes = ProtectedData.Protect(plain, DpapiEntropy, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(tmpPath, protectedBytes);

                try
                {
                    File.Move(tmpPath, _keyFilePath, overwrite: false);
                }
                catch (IOException) when (File.Exists(_keyFilePath))
                {
                    // Concurrent writer won the race; discard temp key and load existing key.
                    try { File.Delete(tmpPath); } catch { }
                    return TryLoadExistingKey();
                }

                _keyId = keyId;
                _aesKey = aesKey;
                keyId = Array.Empty<byte>();
                aesKey = Array.Empty<byte>();
                return true;
            }
            catch (Exception ex)
            {
                _logger?.Report($"[TelemetryCrypto] Failed to create telemetry.key: {ex.Message}");
                try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                return false;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(plain);
                if (keyId.Length > 0) CryptographicOperations.ZeroMemory(keyId);
                if (aesKey.Length > 0) CryptographicOperations.ZeroMemory(aesKey);
            }
        }

        public byte[] GetKeyIdSnapshot()
        {
            lock (_keyLock)
            {
                return _keyId.Length == KeyIdSize ? (byte[])_keyId.Clone() : Array.Empty<byte>();
            }
        }

        public byte[] EncryptBatchFrame(ReadOnlySpan<byte> utf8Json, long batchUnixMs, int recordCount)
        {
            if (recordCount < 0) throw new ArgumentOutOfRangeException(nameof(recordCount));

            lock (_keyLock)
            {
                if (_disposed) throw new ObjectDisposedException(nameof(TelemetryCryptoService));
                if (!EnsureKeyLoaded())
                {
                    throw new InvalidOperationException("Telemetry encryption key is unavailable.");
                }

                byte flags = 0;
                ReadOnlySpan<byte> plaintextSpan = utf8Json;
                byte[]? compressedBuffer = null;

                if (utf8Json.Length >= GzipThresholdBytes)
                {
                    using var ms = new MemoryStream();
                    using (var gz = new GZipStream(ms, CompressionLevel.Fastest, leaveOpen: true))
                    {
                        gz.Write(utf8Json);
                    }
                    if (ms.Length < utf8Json.Length)
                    {
                        compressedBuffer = ms.ToArray();
                        plaintextSpan = compressedBuffer;
                        flags |= FlagGzip;
                    }
                }

                int cipherLen = plaintextSpan.Length;
                if (cipherLen > MaxCiphertextBytes)
                {
                    throw new InvalidOperationException($"Telemetry batch size ({cipherLen} bytes) exceeds maximum allowed ({MaxCiphertextBytes} bytes).");
                }

                byte[] frame = new byte[HeaderSize + cipherLen];
                Span<byte> header = frame.AsSpan(0, HeaderSize);
                Span<byte> nonce = frame.AsSpan(26, NonceSize);
                Span<byte> tag = frame.AsSpan(38, TagSize);
                Span<byte> ciphertext = frame.AsSpan(HeaderSize, cipherLen);

                MagicBytes.CopyTo(header.Slice(0, 4));
                header[4] = FrameVersion;
                header[5] = flags;
                _keyId.CopyTo(header.Slice(6, KeyIdSize));
                BinaryPrimitives.WriteInt64LittleEndian(header.Slice(14, 8), batchUnixMs);
                BinaryPrimitives.WriteInt32LittleEndian(header.Slice(22, 4), recordCount);
                RandomNumberGenerator.Fill(nonce);
                BinaryPrimitives.WriteInt32LittleEndian(header.Slice(54, 4), cipherLen);

                Span<byte> aad = stackalloc byte[AadSize];
                BuildAad(header, aad);

                using var aes = new AesGcm(_aesKey, TagSize);
                aes.Encrypt(nonce, plaintextSpan, ciphertext, tag, aad);

                if (compressedBuffer != null)
                {
                    CryptographicOperations.ZeroMemory(compressedBuffer);
                }

                return frame;
            }
        }

        public bool TryReadNextFrame(Stream stream, out DecryptedTelemetryFrame? frame)
        {
            frame = null;
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            byte[] header = new byte[HeaderSize];
            int headerRead = ReadExactAtLeastOrEof(stream, header, HeaderSize);
            if (headerRead == 0)
            {
                return false;
            }
            if (headerRead < HeaderSize)
            {
                // Truncated tail header after an unclean shutdown.
                return false;
            }

            if (!ValidateHeaderPrefix(header, out byte flags, out long batchUnixMs, out int recordCount, out int cipherLen))
            {
                throw new CryptographicException("Invalid telemetry frame header.");
            }

            byte[] ciphertext = new byte[cipherLen];
            int bodyRead = ReadExactAtLeastOrEof(stream, ciphertext, cipherLen);
            if (bodyRead < cipherLen)
            {
                // Truncated tail frame body after an unclean shutdown.
                return false;
            }

            byte[] plaintext = new byte[cipherLen];
            try
            {
                lock (_keyLock)
                {
                    if (_disposed) throw new ObjectDisposedException(nameof(TelemetryCryptoService));
                    if (!EnsureKeyLoaded())
                    {
                        throw new InvalidOperationException("Telemetry encryption key is unavailable.");
                    }

                    if (!CryptographicOperations.FixedTimeEquals(header.AsSpan(6, KeyIdSize), _keyId))
                    {
                        throw new CryptographicException("Telemetry frame KeyId does not match the active telemetry.key.");
                    }

                    Span<byte> aad = stackalloc byte[AadSize];
                    BuildAad(header, aad);

                    ReadOnlySpan<byte> nonce = header.AsSpan(26, NonceSize);
                    ReadOnlySpan<byte> tag = header.AsSpan(38, TagSize);

                    using var aes = new AesGcm(_aesKey, TagSize);
                    aes.Decrypt(nonce, ciphertext, tag, plaintext, aad);
                }

                bool isGzip = (flags & FlagGzip) != 0;
                byte[] utf8Json = isGzip ? DecompressBounded(plaintext) : plaintext;

                frame = new DecryptedTelemetryFrame
                {
                    BatchUnixMs = batchUnixMs,
                    RecordCount = recordCount,
                    WasCompressed = isGzip,
                    Utf8JsonPayload = utf8Json
                };
                return true;
            }
            finally
            {
                if ((flags & FlagGzip) != 0)
                {
                    CryptographicOperations.ZeroMemory(plaintext);
                }
            }
        }

        public static bool TryReadFrameHeader(Stream stream, out TelemetryFrameHeader header)
        {
            header = default;
            if (stream == null) return false;

            Span<byte> raw = stackalloc byte[HeaderSize];
            int totalRead = 0;
            while (totalRead < HeaderSize)
            {
                int n = stream.Read(raw.Slice(totalRead));
                if (n <= 0) break;
                totalRead += n;
            }

            if (totalRead < HeaderSize)
            {
                return false;
            }

            if (!ValidateHeaderPrefix(raw, out byte flags, out long batchUnixMs, out int recordCount, out int cipherLen))
            {
                return false;
            }

            if (stream.CanSeek)
            {
                long remaining = stream.Length - stream.Position;
                if (remaining < cipherLen)
                {
                    return false;
                }
                stream.Seek(cipherLen, SeekOrigin.Current);
            }
            else
            {
                byte[] skipBuf = new byte[Math.Min(8192, cipherLen)];
                int left = cipherLen;
                while (left > 0)
                {
                    int r = stream.Read(skipBuf, 0, Math.Min(skipBuf.Length, left));
                    if (r <= 0) return false;
                    left -= r;
                }
            }

            ulong keyIdHash = BinaryPrimitives.ReadUInt64LittleEndian(raw.Slice(6, KeyIdSize));
            header = new TelemetryFrameHeader(raw[4], flags, keyIdHash, batchUnixMs, recordCount, cipherLen);
            return true;
        }

        private static bool ValidateHeaderPrefix(
            ReadOnlySpan<byte> header,
            out byte flags,
            out long batchUnixMs,
            out int recordCount,
            out int cipherLen)
        {
            flags = 0;
            batchUnixMs = 0;
            recordCount = 0;
            cipherLen = 0;

            if (header.Length < HeaderSize) return false;
            if (!header.Slice(0, 4).SequenceEqual(MagicBytes)) return false;
            if (header[4] != FrameVersion) return false;

            flags = header[5];
            batchUnixMs = BinaryPrimitives.ReadInt64LittleEndian(header.Slice(14, 8));
            recordCount = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(22, 4));
            cipherLen = BinaryPrimitives.ReadInt32LittleEndian(header.Slice(54, 4));

            if (recordCount < 0) return false;
            if (cipherLen < 0 || cipherLen > MaxCiphertextBytes) return false;
            return true;
        }

        private static void BuildAad(ReadOnlySpan<byte> header, Span<byte> aad)
        {
            // [0..25] (26 bytes: Magic, Version, Flags, KeyId, BatchUnixMs, RecordCount) + [54..57] (4 bytes: CiphertextLen)
            header.Slice(0, 26).CopyTo(aad.Slice(0, 26));
            header.Slice(54, 4).CopyTo(aad.Slice(26, 4));
        }

        private static int ReadExactAtLeastOrEof(Stream stream, byte[] buffer, int count)
        {
            int total = 0;
            while (total < count)
            {
                int read = stream.Read(buffer, total, count - total);
                if (read <= 0) break;
                total += read;
            }
            return total;
        }

        private static byte[] DecompressBounded(byte[] compressed)
        {
            using var input = new MemoryStream(compressed, writable: false);
            using var gzip = new GZipStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream();
            byte[] chunk = new byte[8192];
            int total = 0;
            int read;
            while ((read = gzip.Read(chunk, 0, chunk.Length)) > 0)
            {
                total += read;
                if (total > MaxDecompressedBytes)
                {
                    throw new InvalidDataException("Decompressed telemetry batch exceeds maximum size.");
                }
                output.Write(chunk, 0, read);
            }
            return output.ToArray();
        }

        public void Dispose()
        {
            lock (_keyLock)
            {
                if (_disposed) return;
                _disposed = true;
                if (_aesKey.Length > 0) CryptographicOperations.ZeroMemory(_aesKey);
                if (_keyId.Length > 0) CryptographicOperations.ZeroMemory(_keyId);
                _aesKey = Array.Empty<byte>();
                _keyId = Array.Empty<byte>();
                _keyLoaded = false;
                IsAvailable = false;
            }
        }
    }
}
