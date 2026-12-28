using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;
using KerkenezNews.Services;
using Xunit;

namespace KerkenezNews.Tests
{
    public sealed class AiEngineAndSummarizerTests : IDisposable
    {
        private readonly string _tempDir;

        public AiEngineAndSummarizerTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "KerkenezNews_AiTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, recursive: true);
            }
            catch { }
        }

        private static int GetFreeTcpPort()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        [Fact]
        public void NewInstallDefaults_UseKerkenezEngineAndPort18787And14kChars()
        {
            var cfg = new ConfigService(_tempDir);
            var s = cfg.Settings;

            Assert.Equal("KerkenezEngine", s.AiBackend);
            Assert.True(s.IsKerkenezEngine);
            Assert.True(s.IsLocalAiBackend);
            Assert.Equal("Gpu", s.KerkenezEngineDevice);
            Assert.True(s.KerkenezEngineKeepInMemory);
            Assert.Equal(18787, s.KerkenezEnginePort);
            Assert.False(s.AutoSummarizeAllAtLaunch);
            Assert.Equal(14000, s.MaxSummaryArticleChars);
            Assert.Equal("http://127.0.0.1:18787/v1/chat/completions", s.GetEffectiveEndpointUrl());
        }

        [Fact]
        public void ExistingUserConfig_PreservesExplicitBackendAndNormalizesInvalidEngineFields()
        {
            string cfgPath = Path.Combine(_tempDir, "config.json");
            File.WriteAllText(cfgPath, """
            {
              "AiBackend": "Ollama",
              "KerkenezEnginePort": -5,
              "KerkenezEngineDevice": "invalid-device",
              "MaxSummaryArticleChars": 0
            }
            """);

            var cfg = new ConfigService(_tempDir);
            Assert.Equal("Ollama", cfg.Settings.AiBackend);
            Assert.Equal(18787, cfg.Settings.KerkenezEnginePort);
            Assert.Equal("Gpu", cfg.Settings.KerkenezEngineDevice);
            Assert.Equal(0, cfg.Settings.MaxSummaryArticleChars);
        }

        [Fact]
        public void BlankAiBackendInConfig_HealsToKerkenezEngine()
        {
            string cfgPath = Path.Combine(_tempDir, "config.json");
            File.WriteAllText(cfgPath, """
            {
              "AiBackend": "",
              "KerkenezEngineDevice": "cpu"
            }
            """);

            var cfg = new ConfigService(_tempDir);
            Assert.Equal("KerkenezEngine", cfg.Settings.AiBackend);
            Assert.Equal("Cpu", cfg.Settings.KerkenezEngineDevice);
        }

        [Fact]
        public void InstallerService_Sha256ParsingVerificationAndBundleReading_WorkCorrectly()
        {
            string sampleFile = Path.Combine(_tempDir, "bundle.bin");
            byte[] payload = Encoding.UTF8.GetBytes("kerkenez-summarization-engine-payload");
            File.WriteAllBytes(sampleFile, payload);
            string actualHash = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

            string manifest = $"{actualHash}  {SummarizationEngineInstallerService.ZipAssetFileName}\n";
            string? parsed = SummarizationEngineInstallerService.ParseExpectedSha256(manifest);
            Assert.Equal(actualHash, parsed);
            Assert.True(SummarizationEngineInstallerService.VerifyFileSha256(sampleFile, actualHash));
            Assert.False(SummarizationEngineInstallerService.VerifyFileSha256(sampleFile, new string('0', 64)));
            Assert.Null(SummarizationEngineInstallerService.ParseExpectedSha256($"{actualHash}  other-file.zip"));

            Assert.True(SummarizationEngineInstallerService.IsNewerVersion("1.0.0", "v1.0.1"));
            Assert.False(SummarizationEngineInstallerService.IsNewerVersion("1.0.0", "v1.0.0"));
            Assert.True(SummarizationEngineInstallerService.IsNewerVersion("", "1.0.0"));

            // Bundle manifest reading + recommended sampling
            string bundleDir = Path.Combine(_tempDir, "engine");
            Directory.CreateDirectory(bundleDir);
            File.WriteAllText(Path.Combine(bundleDir, "llama-server.exe"), "stub");
            File.WriteAllText(Path.Combine(bundleDir, "model.gguf"), "stub");
            File.WriteAllText(Path.Combine(bundleDir, "bundle.json"), """
            {
              "engine_version": "1.2.3",
              "binary": "llama-server.exe",
              "model": "model.gguf",
              "model_id": "kerkenez-sum-qwen3-1.7b",
              "default_port": 18787,
              "recommended_sampling": {
                "news_summary": { "temperature": 0.2, "max_tokens": 320 },
                "ask_more": { "temperature": 0.0, "max_tokens": 1024 }
              }
            }
            """);

            var status = SummarizationEngineInstallerService.GetStatus(bundleDir);
            Assert.True(status.IsInstalled);
            Assert.Equal("1.2.3", status.InstalledVersion);

            var sumSampling = SummarizationEngineInstallerService.GetRecommendedSampling("news_summary", 0.5, 500, bundleDir);
            Assert.Equal(0.2, sumSampling.Temperature);
            Assert.Equal(320, sumSampling.MaxTokens);

            var askSampling = SummarizationEngineInstallerService.GetRecommendedSampling("ask_more", 0.5, 500, bundleDir);
            Assert.Equal(0.0, askSampling.Temperature);
            Assert.Equal(1024, askSampling.MaxTokens);
        }

        [Fact]
        public void InstallerService_ExtractZipSafely_BlocksPathTraversal()
        {
            string badZip = Path.Combine(_tempDir, "traversal.zip");
            using (var archive = ZipFile.Open(badZip, ZipArchiveMode.Create))
            {
                var entry = archive.CreateEntry("../escape.txt");
                using var sw = new StreamWriter(entry.Open());
                sw.Write("evil");
            }

            string extractDir = Path.Combine(_tempDir, "extract");
            Assert.Throws<InvalidDataException>(() => SummarizationEngineInstallerService.ExtractZipSafely(badZip, extractDir));
        }

        [Fact]
        public async Task LlamaServerManager_IsServerReadyAsync_RejectsLoadingAndErrorPayloads()
        {
            Assert.False(LlamaServerManager.IsHealthPayloadReady("{\"status\":\"loading model\"}"));
            Assert.False(LlamaServerManager.IsHealthPayloadReady("{\"status\":\"loading\"}"));
            Assert.False(LlamaServerManager.IsHealthPayloadReady("{\"status\": \"loading\"}"));
            Assert.False(LlamaServerManager.IsHealthPayloadReady("{\"status\":\"error\"}"));
            Assert.True(LlamaServerManager.IsHealthPayloadReady("{\"status\":\"ok\"}"));
            Assert.True(LlamaServerManager.IsHealthPayloadReady("ok"));

            int port = GetFreeTcpPort();
            string currentBody = "{\"status\":\"loading model\"}";

            using var http = new HttpListener();
            http.Prefixes.Add($"http://127.0.0.1:{port}/");
            http.Start();

            using var cts = new CancellationTokenSource();
            var serverTask = Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    try
                    {
                        var ctx = await http.GetContextAsync().WaitAsync(cts.Token);
                        byte[] bytes = Encoding.UTF8.GetBytes(currentBody);
                        ctx.Response.ContentType = "application/json";
                        ctx.Response.StatusCode = 200;
                        await ctx.Response.OutputStream.WriteAsync(bytes);
                        ctx.Response.Close();
                    }
                    catch
                    {
                        break;
                    }
                }
            });

            try
            {
                using var mgr = new LlamaServerManager();
                Assert.False(await mgr.IsServerReadyAsync("127.0.0.1", port));

                currentBody = "{\"status\":\"error\"}";
                Assert.False(await mgr.IsServerReadyAsync("127.0.0.1", port));

                currentBody = "{\"status\":\"ok\"}";
                Assert.True(await mgr.IsServerReadyAsync("127.0.0.1", port));
            }
            finally
            {
                cts.Cancel();
                http.Stop();
                await serverTask;
            }
        }

        [Fact]
        public void CleanLlmSummary_StripsThinkingTags()
        {
            string raw = "<think>Let me analyze this article carefully.\nBullet 1 should be concise.</think>\nSummary:\n- **Revenue rose 15%** in Q3.\n- Cloud adoption accelerated.\n\n**Impact:** Strengthens market leadership.";
            string cleaned = LlmSummarizerService.CleanLlmSummary(raw);

            Assert.DoesNotContain("<think>", cleaned);
            Assert.DoesNotContain("analyze this article", cleaned);
            Assert.DoesNotContain("Summary:", cleaned);
            Assert.Contains("**Revenue rose 15%**", cleaned);
            Assert.Contains("**Impact:**", cleaned);
        }

        [Fact]
        public void PrepareArticleBodyForSummary_UsesSmartHeadPlusTailTruncation()
        {
            string headText = "HEAD_LEAD_PARAGRAPH: Central bank announced a rate cut today. " + new string('A', 600);
            string middleText = "\n\nMIDDLE_FILLER_SECTION " + new string('M', 1500) + "\n\n";
            string tailText = new string('Z', 250) + " TAIL_OUTLOOK_CONCLUSION: Analysts expect growth to rebound in Q4.";
            string full = headText + middleText + tailText;

            string truncated = LlmSummarizerService.PrepareArticleBodyForSummary(full, 1000);

            Assert.Contains("HEAD_LEAD_PARAGRAPH", truncated);
            Assert.Contains("TAIL_OUTLOOK_CONCLUSION", truncated);
            Assert.Contains("Middle article content truncated", truncated);
            Assert.DoesNotContain("MIDDLE_FILLER_SECTION", truncated);

            // Unlimited (0) keeps full content
            Assert.Equal(full, LlmSummarizerService.PrepareArticleBodyForSummary(full, 0));
        }

        [Fact]
        public void PrepareArticleBodyForSummary_StripsLinkUrlsAndEdgeNavRuns()
        {
            string raw =
                "- [GÜNDEM](https://example.com/gundem)\n" +
                "- [TÜRKİYE](https://example.com/turkiye)\n" +
                "- [DÜNYA](https://example.com/dunya)\n" +
                "- [EKONOMİ](https://example.com/ekonomi)\n\n" +
                "The central bank published its [quarterly outlook](https://example.com/very/long/report/path?tracking=12345) today, citing steady growth.\n\n" +
                "Analysts reviewed the [policy summary](https://example.com/policy/details/full-text-2026) and updated forecasts.";

            string prepared = LlmSummarizerService.PrepareArticleBodyForSummary(raw, 14000);

            Assert.DoesNotContain("https://example.com/gundem", prepared);
            Assert.DoesNotContain("TÜRKİYE", prepared);
            Assert.DoesNotContain("https://example.com/very/long/report/path", prepared);
            Assert.Contains("The central bank published its quarterly outlook today", prepared);
            Assert.Contains("Analysts reviewed the policy summary and updated forecasts.", prepared);
        }

        [Fact]
        public void EstimatedReadingMinutes_IgnoresLongMarkdownUrls()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < 40; i++)
            {
                sb.Append($"[word{i}](https://example.com/some/very/long/url/with/many/segments/and/query/parameters?id={i}&ref=feed) ");
            }

            var article = new NewsArticle { ContentClean = sb.ToString() };
            Assert.Equal(1, article.EstimatedReadingMinutes);
        }

        [Fact]
        public async Task SummarizeSingleAndBatch_UseNonContradictoryPromptsAndStripThinkingTags()
        {
            int port = GetFreeTcpPort();
            string endpoint = $"http://127.0.0.1:{port}/v1/chat/completions";
            var capturedRequests = new List<JsonDocument>();

            using var http = new HttpListener();
            http.Prefixes.Add($"http://127.0.0.1:{port}/");
            http.Start();

            using var cts = new CancellationTokenSource();
            int callIndex = 0;
            var serverTask = Task.Run(async () =>
            {
                while (!cts.IsCancellationRequested)
                {
                    try
                    {
                        var ctx = await http.GetContextAsync().WaitAsync(cts.Token);
                        using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                        string body = await reader.ReadToEndAsync();
                        capturedRequests.Add(JsonDocument.Parse(body));

                        int idx = Interlocked.Increment(ref callIndex);
                        string replyContent = idx == 1
                            ? "<think>internal thoughts</think>\n- **Single fact** reported.\n\n**Impact:** Key takeaway."
                            : "<think>batch reasoning</think>\n=== ARTICLE 1 ===\n- **Fact 1**.\n\n**Impact:** Impact 1.\n\n=== ARTICLE 2 ===\n<thought>nested thought</thought>\n- **Fact 2**.\n\n**Impact:** Impact 2.";

                        string json = JsonSerializer.Serialize(new
                        {
                            choices = new[] { new { message = new { content = replyContent } } }
                        });
                        byte[] bytes = Encoding.UTF8.GetBytes(json);
                        ctx.Response.ContentType = "application/json";
                        ctx.Response.StatusCode = 200;
                        await ctx.Response.OutputStream.WriteAsync(bytes);
                        ctx.Response.Close();
                    }
                    catch
                    {
                        break;
                    }
                }
            });

            try
            {
                var svc = new LlmSummarizerService();

                // 1. Single call using KerkenezEngine -> verifies deduplicated user prompt & bundle sampling defaults
                var engineSettings = new AppSettings
                {
                    AiBackend = "KerkenezEngine",
                    KerkenezEnginePort = port,
                    Temperature = 1.4,
                    MaxTokens = 999
                };
                var art1 = new NewsArticle { Id = "a1", Title = "Story One", FeedName = "Wire", ContentClean = "Body one.", PublishedUtc = DateTime.UtcNow };
                string singleSum = await svc.SummarizeArticleAsync(art1, engineSettings, fastFailOnConnectionRefused: true);

                Assert.DoesNotContain("<think>", singleSum);
                Assert.Contains("**Single fact**", singleSum);

                // 2. Batch call using Cloud backend -> verifies batch system prompt is sent (not single-article prompt forbidding headers)
                var cloudSettings = new AppSettings
                {
                    AiBackend = "Cloud",
                    CloudApiUrl = endpoint,
                    CloudModelName = "test-model"
                };
                var batch = new List<NewsArticle>
                {
                    new NewsArticle { Id = "b1", Title = "Batch One", FeedName = "Wire", ContentClean = "Body B1.", PublishedUtc = DateTime.UtcNow },
                    new NewsArticle { Id = "b2", Title = "Batch Two", FeedName = "Wire", ContentClean = "Body B2.", PublishedUtc = DateTime.UtcNow }
                };
                await svc.SummarizeArticlesBatchAsync(batch, cloudSettings);

                Assert.Equal(2, capturedRequests.Count);

                // Verify single call user message has no duplicated prompt instructions and uses KerkenezEngine sampling
                var singleReq = capturedRequests[0].RootElement;
                Assert.Equal(0.2, singleReq.GetProperty("temperature").GetDouble(), 3);
                Assert.Equal(320, singleReq.GetProperty("max_tokens").GetInt32());
                string singleUserMsg = singleReq.GetProperty("messages")[1].GetProperty("content").GetString() ?? "";
                Assert.DoesNotContain("Summarize the article above in 2-3", singleUserMsg);

                // Verify batch call uses DefaultBatchSystemPrompt
                var batchReq = capturedRequests[1].RootElement;
                string batchSysMsg = batchReq.GetProperty("messages")[0].GetProperty("content").GetString() ?? "";
                Assert.Contains("=== ARTICLE {N} ===", batchSysMsg);
                Assert.DoesNotContain("Start directly with '- '", batchSysMsg);

                // Verify batch parsed & stripped thinking tags cleanly
                Assert.Contains("**Fact 1**", batch[0].Summary);
                Assert.DoesNotContain("<think>", batch[0].Summary);
                Assert.Contains("**Fact 2**", batch[1].Summary);
                Assert.DoesNotContain("<thought>", batch[1].Summary);
            }
            finally
            {
                cts.Cancel();
                http.Stop();
                await serverTask;
                foreach (var d in capturedRequests) d.Dispose();
            }
        }
    }
}
