using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;
using KerkenezNews.Services;

namespace KerkenezNews.Cli
{
    internal static class SummarizeWorker
    {
        public static async Task<int> RunAsync(
            ParsedCliArgs args,
            ConfigService configService,
            NewsDatabaseService db,
            CancellationToken ct)
        {
            db.Initialize();

            string mutexName = BuildWorkerMutexName(db.DatabasePath);
            using var mutex = new Mutex(false, mutexName);
            bool acquired = false;

            try
            {
                try
                {
                    acquired = mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    acquired = true;
                }

                if (!acquired)
                {
                    // Another summarize worker is already active on this DB and will pick up newly queued jobs.
                    return 0;
                }

                AppSettings effectiveSettings = CliCommands.BuildEffectiveSettings(configService.Settings, args);
                bool allowStartLlama = args.HasFlag("start-llama");
                bool fetchFull = args.HasFlag("fetch-full") || effectiveSettings.AutoFetchFullWebContent;
                int idleSeconds = Math.Clamp(args.GetIntOption("llama-idle-seconds") ?? 0, 0, 1800);

                if (effectiveSettings.IsAiDisabled)
                {
                    return 0;
                }

                using var llamaManager = allowStartLlama ? new LlamaServerManager() : null;
                bool startedLlamaHere = false;
                var parser = new FeedParserService();
                var summarizer = new LlmSummarizerService();

                DateTime? emptySinceUtc = null;

                while (!ct.IsCancellationRequested)
                {
                    var job = db.TryClaimNextSummaryJob(Environment.ProcessId, TimeSpan.FromMinutes(5));
                    if (job == null)
                    {
                        if (startedLlamaHere && idleSeconds > 0)
                        {
                            emptySinceUtc ??= DateTime.UtcNow;
                            if ((DateTime.UtcNow - emptySinceUtc.Value).TotalSeconds < idleSeconds)
                            {
                                await Task.Delay(500, ct).ConfigureAwait(false);
                                continue;
                            }
                        }
                        break;
                    }

                    emptySinceUtc = null;

                    try
                    {
                        if (allowStartLlama &&
                            !startedLlamaHere &&
                            llamaManager != null &&
                            string.Equals(effectiveSettings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase))
                        {
                            bool ready = await llamaManager.StartAsync(
                                effectiveSettings.LlamaModelPath,
                                effectiveSettings.LlamaServerPort,
                                effectiveSettings.LlamaGpuLayers,
                                effectiveSettings.LlamaContextSize,
                                logger: null,
                                ct).ConfigureAwait(false);

                            if (!ready)
                            {
                                db.FailSummaryJob(job.Id, "Failed to start llama-server with --start-llama.");
                                continue;
                            }
                            startedLlamaHere = true;
                        }

                        if (fetchFull &&
                            (job.ContentClean?.Length ?? 0) < 400 &&
                            !string.IsNullOrWhiteSpace(job.Url))
                        {
                            try
                            {
                                string fullText = await parser.FetchFullArticleTextAsync(job.Url, ct).ConfigureAwait(false);
                                if (!string.IsNullOrWhiteSpace(fullText) && fullText.Length > (job.ContentClean?.Length ?? 0))
                                {
                                    job.ContentClean = fullText;
                                    db.UpdateArticleContent(job.Id, fullText);
                                }
                            }
                            catch
                            {
                                // Fall back to existing RSS snippet if web fetch fails
                            }
                        }

                        string summary = await summarizer.SummarizeArticleAsync(
                            job,
                            effectiveSettings,
                            ct,
                            fastFailOnConnectionRefused: true).ConfigureAwait(false);

                        if (LlmSummarizerService.IsErrorPlaceholderSummary(summary))
                        {
                            db.FailSummaryJob(job.Id, summary);
                        }
                        else
                        {
                            db.CompleteSummaryJob(job.Id, summary);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        db.RequeueStaleOrDeadJob(job.Id, job.SummaryPriority);
                        break;
                    }
                    catch (Exception ex)
                    {
                        db.FailSummaryJob(job.Id, ex.Message);
                    }
                }

                return 0;
            }
            finally
            {
                if (acquired)
                {
                    try { mutex.ReleaseMutex(); } catch { }
                }
            }
        }

        public static bool SpawnDetached(
            string dataDir,
            ParsedCliArgs sourceArgs)
        {
            try
            {
                string? exePath = Environment.ProcessPath;
                if (string.IsNullOrWhiteSpace(exePath) || !File.Exists(exePath))
                {
                    return false;
                }

                var argList = new System.Collections.Generic.List<string>
                {
                    "_summarize-worker",
                    "--data-dir",
                    QuoteArg(dataDir)
                };

                if (sourceArgs.HasFlag("fetch-full")) argList.Add("--fetch-full");
                // CRITICAL: Only forward --start-llama when explicitly requested by the caller.
                if (sourceArgs.HasFlag("start-llama")) argList.Add("--start-llama");

                int? idleSecs = sourceArgs.GetIntOption("llama-idle-seconds");
                if (idleSecs.HasValue)
                {
                    argList.Add("--llama-idle-seconds");
                    argList.Add(idleSecs.Value.ToString());
                }

                string? endpoint = sourceArgs.GetOption("endpoint");
                if (!string.IsNullOrWhiteSpace(endpoint))
                {
                    argList.Add("--endpoint");
                    argList.Add(QuoteArg(endpoint));
                }

                string? model = sourceArgs.GetOption("model");
                if (!string.IsNullOrWhiteSpace(model))
                {
                    argList.Add("--model");
                    argList.Add(QuoteArg(model));
                }

                string? backend = sourceArgs.GetOption("backend");
                if (!string.IsNullOrWhiteSpace(backend))
                {
                    argList.Add("--backend");
                    argList.Add(QuoteArg(backend));
                }

                var psi = new ProcessStartInfo
                {
                    FileName = exePath,
                    Arguments = string.Join(" ", argList),
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? Environment.CurrentDirectory
                };

                using var proc = Process.Start(psi);
                return proc != null;
            }
            catch
            {
                return false;
            }
        }

        private static string QuoteArg(string value)
        {
            if (string.IsNullOrEmpty(value)) return "\"\"";
            return "\"" + value.Replace("\"", "\\\"") + "\"";
        }

        private static string BuildWorkerMutexName(string dbPath)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(dbPath.ToLowerInvariant()));
            return "Local\\KerkenezNews_SummarizeWorker_" + Convert.ToHexString(hash, 0, 8);
        }
    }
}
