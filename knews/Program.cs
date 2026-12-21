using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Services;

namespace KerkenezNews.Cli
{
    internal static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;

            var parsed = CliArgsParser.Parse(args, out string? parseError);
            if (!string.IsNullOrWhiteSpace(parseError))
            {
                return CliCommands.Fail(parsed, CliCommands.ExitUsageError, "invalid_args", parseError);
            }

            if (parsed.Skill)
            {
                Console.Write(KnewsSkillDocument.Markdown);
                return CliCommands.ExitOk;
            }

            if (parsed.Version)
            {
                string ver = ConfigService.GetCurrentVersion();
                if (parsed.Json)
                {
                    Console.WriteLine($"{{\"ok\":true,\"version\":\"{ver}\"}}");
                }
                else
                {
                    Console.WriteLine($"knews {ver}");
                }
                return CliCommands.ExitOk;
            }

            if (parsed.Help || parsed.Positionals.Count == 0)
            {
                PrintHelp();
                return CliCommands.ExitOk;
            }

            if (!string.IsNullOrWhiteSpace(parsed.DataDir))
            {
                ConfigService.ConfigureDataDirectory(parsed.DataDir);
            }

            var configService = new ConfigService(parsed.DataDir);
            var db = new NewsDatabaseService(configService.InstanceDatabaseFilePath);
            using var cts = new CancellationTokenSource();
            Console.CancelKeyPress += (s, e) =>
            {
                e.Cancel = true;
                cts.Cancel();
            };

            string cmd = parsed.Positionals[0].Trim().ToLowerInvariant();
            try
            {
                return cmd switch
                {
                    "status" => CliCommands.Status(parsed, configService, db),
                    "profile" => CliCommands.Profile(parsed, configService),
                    "feeds" => CliCommands.Feeds(parsed, db),
                    "sync" => await CliCommands.SyncAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    "list" => CliCommands.List(parsed, configService, db),
                    "search" => CliCommands.Search(parsed, db),
                    "read" => await CliCommands.ReadAsync(parsed, db, cts.Token).ConfigureAwait(false),
                    "mark" => CliCommands.Mark(parsed, db),
                    "top" => await CliCommands.TopAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    "summary" => await CliCommands.SummaryAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    "summarize" => await CliCommands.SummarizeAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    "ask" => await CliCommands.AskAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    "feedback" => CliCommands.Feedback(parsed, configService, db),
                    "_summarize-worker" => await SummarizeWorker.RunAsync(parsed, configService, db, cts.Token).ConfigureAwait(false),
                    _ => CliCommands.Fail(parsed, CliCommands.ExitUsageError, "unknown_command", $"Unknown command '{cmd}'. Run 'knews --help' for usage.")
                };
            }
            catch (OperationCanceledException)
            {
                return CliCommands.Fail(parsed, CliCommands.ExitRuntimeError, "cancelled", "Operation was cancelled.");
            }
            catch (Exception ex)
            {
                return CliCommands.Fail(parsed, CliCommands.ExitRuntimeError, "runtime_error", ex.Message);
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine($@"knews {ConfigService.GetCurrentVersion()} — Kerkenez News Companion CLI

USAGE:
  knews <command> [options]

GLOBAL OPTIONS:
  --json                 Structured JSON output on stdout (errors on stderr)
  --data-dir <dir>       Override Kerkenez News data directory (env: KERKENEZ_NEWS_DATA_DIR)
  --skill                Print bundled agent SKILL.md instructions
  --version, -v          Print CLI version
  --help, -h             Show this help

COMMANDS:
  status                 Show DB path, counts, sync status, AI backend & telemetry maturity
  profile                Show local recommendation profile & telemetry signal counts
  feeds list             List configured feeds and unread counts
  feeds add <url>        Add a feed [--name <name>] [--category <cat>]
  feeds pause|resume <id>  Enable or disable a feed
  feeds remove <id> --yes  Remove a feed and its articles
  sync                   Fetch feeds [--feed <id>] [--max-age <minutes>]
  list                   List articles [--unread] [--bookmarked] [--feed <id>] [--category <cat>]
                                       [--sort recommended|date|source|title] [--mode focused|balanced|exploratory]
                                       [--limit N] [--plain]
  search <query>         Search headlines/content/summaries [--unread] [--feed <id>] [--limit N] [--plain]
  read <id>              Read article text & links [--fetch-full] [--mark-read] [--plain]
  mark <action> <id...>  Update read|unread|bookmark|unbookmark state
  top                    Telemetry-ranked headlines for agent briefings:
                         [--count 5] [--sync] [--max-age <mins>] [--mode focused|balanced|exploratory]
                         [--include-explore] [--include-read] [--summarize-bg] [--fetch-full] [--plain]
  summary <id>           Get article summary [--wait] [--timeout 45] [--force] [--fetch-full] [--plain]
  summarize <id...>      Summarize articles [--bg] [--force] [--fetch-full] [--plain]
  ask <id> ""<question>""  Ask a grounded follow-up question about an article [--fetch-full] [--plain]
  feedback <id...>       Record agent telemetry [--signal opened|summary-read|followup|dismissed|skipped] [--mark-read]

LLM & LLAMA-SERVER FLAGS:
  --endpoint <url>       Override OpenAI-compatible endpoint URL for this invocation
  --model <name>         Override model name for this invocation
  --backend <name>       Override backend (KerkenezEngine|LlamaCpp|Ollama|Cloud) for this invocation
  --start-llama          OPT-IN: Allow knews / background worker to start llama-server.exe
  --llama-idle-seconds N Keep --start-llama server warm for N seconds after queue empties (default 0)

  WARNING (VRAM / OOM):
  By default, knews NEVER spawns llama-server.exe. In agent setups (e.g., KerkenezAgent)
  that already hold a local LLM in GPU VRAM, DO NOT pass --start-llama—spawning a second
  llama-server risks GPU OOM or severe VRAM thrashing. Omit --start-llama and point knews
  at the already-running endpoint via config.json or --endpoint.");
        }
    }
}
