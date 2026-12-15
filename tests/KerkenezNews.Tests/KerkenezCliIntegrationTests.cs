using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;
using KerkenezNews.Services;
using Xunit;

namespace KerkenezNews.Tests
{
    public sealed class KnewsCliIntegrationTests : IDisposable
    {
        private readonly string _tempDir;
        private readonly string _knewsExePath;

        public KnewsCliIntegrationTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "KerkenezNews_CliTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);

            // Locate built knews.exe relative to test assembly output
            string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
            string debugExe = Path.Combine(repoRoot, "knews", "bin", "Debug", "net10.0-windows", "knews.exe");
            string releaseExe = Path.Combine(repoRoot, "knews", "bin", "Release", "net10.0-windows", "knews.exe");
            _knewsExePath = File.Exists(debugExe) ? debugExe : releaseExe;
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

        private async Task<(int ExitCode, string StdOut, string StdErr)> RunCliAsync(string arguments, int timeoutMs = 20000)
        {
            Assert.True(File.Exists(_knewsExePath), $"knews.exe not found at {_knewsExePath}");

            var psi = new ProcessStartInfo
            {
                FileName = _knewsExePath,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            using var proc = Process.Start(psi)!;
            var outTask = proc.StandardOutput.ReadToEndAsync();
            var errTask = proc.StandardError.ReadToEndAsync();

            using var cts = new CancellationTokenSource(timeoutMs);
            await proc.WaitForExitAsync(cts.Token);
            return (proc.ExitCode, await outTask, await errTask);
        }

        private static int GetFreeTcpPort()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }

        [Fact]
        public async Task SkillAndHelp_IncludeVramOomWarning()
        {
            var skillRes = await RunCliAsync("--skill");
            Assert.Equal(0, skillRes.ExitCode);
            Assert.Contains("--start-llama", skillRes.StdOut);
            Assert.Contains("VRAM / OOM", skillRes.StdOut);

            var helpRes = await RunCliAsync("--help");
            Assert.Equal(0, helpRes.ExitCode);
            Assert.Contains("--start-llama", helpRes.StdOut);
            Assert.Contains("OOM", helpRes.StdOut);
        }

        [Fact]
        public async Task BasicCommands_WorkEndToEndWithJson()
        {
            var db = new NewsDatabaseService(Path.Combine(_tempDir, "news.db"));
            db.Initialize();
            var feed = db.GetFeedsWithCounts().First();
            db.MergeArticles(feed.Id, feed.Name, new List<NewsArticle>
            {
                new NewsArticle
                {
                    Id = "11112222333344445555666677778888",
                    FeedId = feed.Id,
                    FeedName = feed.Name,
                    Title = "Semiconductor Factory Opens",
                    Url = "https://example.com/fab",
                    ContentClean = "New fab ramps 2nm production in Q4.",
                    PublishedUtc = DateTime.UtcNow
                }
            });

            var status = await RunCliAsync($"status --data-dir \"{_tempDir}\" --json");
            Assert.Equal(0, status.ExitCode);
            using (var doc = JsonDocument.Parse(status.StdOut))
            {
                Assert.True(doc.RootElement.GetProperty("ok").GetBoolean());
                Assert.Equal(1, doc.RootElement.GetProperty("articles_unread").GetInt32());
            }

            var search = await RunCliAsync($"search \"Semiconductor\" --data-dir \"{_tempDir}\" --json");
            Assert.Equal(0, search.ExitCode);
            using (var doc = JsonDocument.Parse(search.StdOut))
            {
                Assert.Equal(1, doc.RootElement.GetProperty("count").GetInt32());
            }

            var read = await RunCliAsync($"read 11112222 --mark-read --data-dir \"{_tempDir}\" --json");
            Assert.Equal(0, read.ExitCode);
            using (var doc = JsonDocument.Parse(read.StdOut))
            {
                Assert.True(doc.RootElement.GetProperty("article").GetProperty("is_read").GetBoolean());
            }

            var feedback = await RunCliAsync($"feedback 11112222 --signal summary-read --data-dir \"{_tempDir}\" --json");
            Assert.Equal(0, feedback.ExitCode);

            var profile = await RunCliAsync($"profile --data-dir \"{_tempDir}\" --json");
            Assert.Equal(0, profile.ExitCode);
            using (var doc = JsonDocument.Parse(profile.StdOut))
            {
                Assert.True(doc.RootElement.GetProperty("meaningful_events").GetInt32() >= 1);
            }
        }

        [Fact]
        public async Task TopSummarizeBg_And_SummaryWait_WorkWithMockEndpoint()
        {
            var db = new NewsDatabaseService(Path.Combine(_tempDir, "news.db"));
            db.Initialize();
            var feed = db.GetFeedsWithCounts().First();
            db.MergeArticles(feed.Id, feed.Name, new List<NewsArticle>
            {
                new NewsArticle
                {
                    Id = "aaaa1111222233334444555566667777",
                    FeedId = feed.Id,
                    FeedName = feed.Name,
                    Title = "Top Ranked AI Story",
                    Url = "https://example.com/ai-story",
                    ContentClean = "A local-first agent framework cuts latency by 80%.",
                    PublishedUtc = DateTime.UtcNow
                }
            });

            int port = GetFreeTcpPort();
            string endpoint = $"http://127.0.0.1:{port}/v1/chat/completions";
            using var http = new HttpListener();
            http.Prefixes.Add($"http://127.0.0.1:{port}/");
            http.Start();

            using var serverCts = new CancellationTokenSource();
            var serverTask = Task.Run(async () =>
            {
                while (!serverCts.IsCancellationRequested)
                {
                    try
                    {
                        var ctx = await http.GetContextAsync().WaitAsync(serverCts.Token);
                        using var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8);
                        _ = await reader.ReadToEndAsync();

                        string json = JsonSerializer.Serialize(new
                        {
                            choices = new[]
                            {
                                new
                                {
                                    message = new
                                    {
                                        content = "- Latency dropped by **80%**.\n\n**Impact:** Enables instant voice briefings."
                                    }
                                }
                            }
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
                var topRes = await RunCliAsync($"top --count 1 --summarize-bg --endpoint \"{endpoint}\" --backend Cloud --plain --data-dir \"{_tempDir}\" --json");
                Assert.Equal(0, topRes.ExitCode);
                using (var doc = JsonDocument.Parse(topRes.StdOut))
                {
                    Assert.True(doc.RootElement.GetProperty("background_worker_started").GetBoolean());
                    Assert.Equal(1, doc.RootElement.GetProperty("summarize_bg_enqueued").GetInt32());
                }

                var sumRes = await RunCliAsync($"summary aaaa1111 --wait --timeout 20 --plain --data-dir \"{_tempDir}\" --json");
                Assert.Equal(0, sumRes.ExitCode);
                using (var doc = JsonDocument.Parse(sumRes.StdOut))
                {
                    Assert.Equal("ready", doc.RootElement.GetProperty("summary_status").GetString());
                    string plain = doc.RootElement.GetProperty("summary_plain").GetString() ?? "";
                    Assert.Contains("80%", plain);
                    Assert.DoesNotContain("**80%**", plain);
                }
            }
            finally
            {
                serverCts.Cancel();
                http.Stop();
                await serverTask;
            }
        }

        [Fact]
        public async Task SummaryWithoutStartLlama_FailsFastWithExitCode4WhenEndpointOffline()
        {
            var db = new NewsDatabaseService(Path.Combine(_tempDir, "news.db"));
            db.Initialize();
            var feed = db.GetFeedsWithCounts().First();
            db.MergeArticles(feed.Id, feed.Name, new List<NewsArticle>
            {
                new NewsArticle
                {
                    Id = "bbbb1111222233334444555566667777",
                    FeedId = feed.Id,
                    FeedName = feed.Name,
                    Title = "Offline LLM Check",
                    Url = "https://example.com/offline",
                    ContentClean = "Body text here.",
                    PublishedUtc = DateTime.UtcNow
                }
            });

            int closedPort = GetFreeTcpPort();
            var sw = Stopwatch.StartNew();
            var res = await RunCliAsync($"summary bbbb1111 --wait --endpoint \"http://127.0.0.1:{closedPort}/v1/chat/completions\" --backend LlamaCpp --data-dir \"{_tempDir}\" --json");
            sw.Stop();

            Assert.Equal(4, res.ExitCode);
            Assert.True(sw.Elapsed.TotalSeconds < 6, $"Expected fast fail without 10-attempt retry, took {sw.Elapsed.TotalSeconds:F1}s");
            Assert.Contains("llm_unavailable", res.StdErr);
        }
    }
}
