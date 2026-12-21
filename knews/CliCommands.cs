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
using KerkenezNews.Services;

namespace KerkenezNews.Cli
{
    internal static class CliCommands
    {
        public const int ExitOk = 0;
        public const int ExitRuntimeError = 1;
        public const int ExitUsageError = 2;
        public const int ExitNotFound = 3;
        public const int ExitLlmUnavailable = 4;
        public const int ExitTimeout = 5;

        internal static readonly JsonSerializerOptions JsonOutOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        internal static readonly JsonSerializerOptions JsonErrorOptions = new JsonSerializerOptions
        {
            WriteIndented = false,
            PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower
        };

        public static AppSettings BuildEffectiveSettings(AppSettings source, ParsedCliArgs args)
        {
            string serialized = JsonSerializer.Serialize(source);
            var clone = JsonSerializer.Deserialize<AppSettings>(serialized) ?? AppSettings.CreateDefault();
            clone.CloudApiKey = source.CloudApiKey;

            string? backend = args.GetOption("backend");
            string? endpoint = args.GetOption("endpoint");
            string? model = args.GetOption("model");

            if (!string.IsNullOrWhiteSpace(backend))
            {
                clone.AiBackend = backend.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(endpoint) && clone.IsExplicitAiDisabled)
            {
                clone.AiBackend = "Cloud";
            }

            if (!string.IsNullOrWhiteSpace(endpoint))
            {
                string trimmed = endpoint.Trim();
                if (clone.IsKerkenezEngine)
                {
                    if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) && uri.IsLoopback && uri.Port > 0)
                    {
                        clone.KerkenezEnginePort = uri.Port;
                    }
                    else
                    {
                        clone.AiBackend = "LlamaCpp";
                        clone.LlamaServerUrl = trimmed;
                    }
                }
                else if (string.Equals(clone.AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase))
                    clone.OllamaServerUrl = trimmed;
                else if (string.Equals(clone.AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase))
                    clone.CloudApiUrl = trimmed;
                else
                    clone.LlamaServerUrl = trimmed;
            }

            if (!string.IsNullOrWhiteSpace(model))
            {
                string trimmed = model.Trim();
                if (string.Equals(clone.AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase))
                    clone.OllamaModelName = trimmed;
                else if (string.Equals(clone.AiBackend, "Cloud", StringComparison.OrdinalIgnoreCase))
                    clone.CloudModelName = trimmed;
                else
                    clone.LlamaModelPath = trimmed;
            }

            return clone;
        }

        internal static async Task<bool> StartLocalLlamaIfNeededAsync(
            LlamaServerManager llamaManager,
            AppSettings effectiveSettings,
            CancellationToken ct)
        {
            if (effectiveSettings.IsKerkenezEngine)
            {
                bool cpuOnly = string.Equals(effectiveSettings.KerkenezEngineDevice, "Cpu", StringComparison.OrdinalIgnoreCase);
                return await llamaManager.StartFromBundleAsync(
                    ConfigService.SummarizationEngineFolder,
                    effectiveSettings.KerkenezEnginePort,
                    cpuOnly,
                    logger: null,
                    ct).ConfigureAwait(false);
            }

            if (string.Equals(effectiveSettings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase))
            {
                return await llamaManager.StartAsync(
                    effectiveSettings.LlamaModelPath,
                    effectiveSettings.LlamaServerPort,
                    effectiveSettings.LlamaGpuLayers,
                    effectiveSettings.LlamaContextSize,
                    logger: null,
                    ct).ConfigureAwait(false);
            }

            return true;
        }

        public static int Status(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db)
        {
            db.Initialize();
            var feeds = db.GetFeedsWithCounts();
            var articles = db.GetArticles();
            var queue = db.GetSummaryQueueStats();
            using var telemetry = new TelemetryService(configService);
            using var recommender = new NewsRecommendationService(telemetry, configService);
            var profile = recommender.GetProfileSnapshot();

            DateTime? lastSync = feeds
                .Where(f => f.LastUpdatedUtc.HasValue)
                .Select(f => f.LastUpdatedUtc!.Value)
                .DefaultIfEmpty()
                .Max();
            if (lastSync == default) lastSync = null;

            var payload = new
            {
                ok = true,
                version = ConfigService.GetCurrentVersion(),
                data_dir = configService.DataDirectory,
                database_path = db.DatabasePath,
                feeds_total = feeds.Count,
                feeds_enabled = feeds.Count(f => f.IsEnabled),
                articles_total = articles.Count,
                articles_unread = articles.Count(a => !a.IsRead),
                articles_bookmarked = articles.Count(a => a.IsBookmarked),
                last_sync_utc = lastSync,
                summaries = queue,
                ai_backend = configService.Settings.AiBackend,
                ai_endpoint = configService.Settings.GetEffectiveEndpointUrl(),
                ai_model = configService.Settings.GetEffectiveModelName(),
                ai_disabled = configService.Settings.IsAiDisabled,
                telemetry_enabled = telemetry.IsEnabled,
                recommendation_maturity = Math.Round(profile.Maturity, 3)
            };

            if (args.Json)
            {
                WriteJson(payload);
            }
            else
            {
                Console.WriteLine($"Kerkenez News CLI v{payload.version}");
                Console.WriteLine($"Database:   {payload.database_path}");
                Console.WriteLine($"Feeds:      {payload.feeds_enabled}/{payload.feeds_total} enabled");
                Console.WriteLine($"Articles:   {payload.articles_unread} unread / {payload.articles_total} total ({payload.articles_bookmarked} bookmarked)");
                Console.WriteLine($"Summaries:  {queue.Ready} ready, {queue.Queued} queued, {queue.Running} running, {queue.Failed} failed");
                Console.WriteLine($"AI Backend: {payload.ai_backend} ({payload.ai_endpoint})");
            }

            return ExitOk;
        }

        public static int Profile(ParsedCliArgs args, ConfigService configService)
        {
            using var telemetry = new TelemetryService(configService);
            using var recommender = new NewsRecommendationService(telemetry, configService);
            var snap = recommender.GetProfileSnapshot();

            var payload = new
            {
                ok = true,
                telemetry_enabled = telemetry.IsEnabled,
                recommendations_enabled = configService.Settings.EnableRecommendations,
                balance_mode = configService.Settings.RecommendationBalance,
                maturity = Math.Round(snap.Maturity, 4),
                effective_signal_count = snap.EffectiveSignalCount,
                meaningful_events = snap.MeaningfulEventCount,
                skip_events = snap.SkipEventCount,
                tracked_feeds = snap.TrackedFeedCount,
                tracked_categories = snap.TrackedCategoryCount,
                tracked_keywords = snap.TrackedKeywordCount
            };

            if (args.Json)
            {
                WriteJson(payload);
            }
            else
            {
                Console.WriteLine($"Maturity: {payload.maturity:P0} ({snap.MeaningfulEventCount} meaningful, {snap.SkipEventCount} skips)");
                Console.WriteLine($"Tracked:  {snap.TrackedFeedCount} feeds, {snap.TrackedCategoryCount} categories, {snap.TrackedKeywordCount} keywords");
            }
            return ExitOk;
        }

        public static int Feeds(ParsedCliArgs args, NewsDatabaseService db)
        {
            db.Initialize();
            string sub = args.Positionals.Count > 1 ? args.Positionals[1].ToLowerInvariant() : "list";

            switch (sub)
            {
                case "list":
                {
                    var feeds = db.GetFeedsWithCounts();
                    if (args.Json)
                    {
                        WriteJson(new
                        {
                            ok = true,
                            count = feeds.Count,
                            feeds = feeds.Select(f => new
                            {
                                id = f.Id,
                                name = f.Name,
                                url = f.Url,
                                web_url = f.WebUrl,
                                category = f.Category.ToString(),
                                is_enabled = f.IsEnabled,
                                unread_count = f.UnreadCount,
                                total_count = f.TotalArticlesCount,
                                last_updated_utc = f.LastUpdatedUtc
                            })
                        });
                    }
                    else
                    {
                        foreach (var f in feeds)
                        {
                            string state = f.IsEnabled ? "on " : "off";
                            Console.WriteLine($"{f.Id[..Math.Min(8, f.Id.Length)]}  [{state}]  {f.UnreadCount,3}/{f.TotalArticlesCount,-3}  {f.Category,-10}  {f.Name}");
                        }
                    }
                    return ExitOk;
                }

                case "add":
                {
                    if (args.Positionals.Count < 3)
                    {
                        return Fail(args, ExitUsageError, "invalid_args", "Usage: knews feeds add <url> [--name <name>] [--category <category>]");
                    }
                    string url = args.Positionals[2].Trim();
                    if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                        (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    {
                        return Fail(args, ExitUsageError, "invalid_url", $"Invalid feed URL: {url}");
                    }

                    string name = args.GetOption("name") ?? uri.Host;
                    FeedCategory cat = FeedCategory.General;
                    string? rawCat = args.GetOption("category");
                    if (!string.IsNullOrWhiteSpace(rawCat) && !Enum.TryParse(rawCat.Trim(), ignoreCase: true, out cat))
                    {
                        return Fail(args, ExitUsageError, "invalid_category", $"Unknown category '{rawCat}'.");
                    }

                    var feed = new NewsFeed
                    {
                        Name = name.Trim(),
                        Url = url,
                        WebUrl = $"{uri.Scheme}://{uri.Host}",
                        Category = cat,
                        IsEnabled = true
                    };
                    db.AddFeed(feed);

                    if (args.Json)
                    {
                        WriteJson(new { ok = true, action = "added", feed });
                    }
                    else
                    {
                        Console.WriteLine($"Added feed {feed.Name} ({feed.Id})");
                    }
                    return ExitOk;
                }

                case "pause":
                case "resume":
                {
                    if (args.Positionals.Count < 3)
                    {
                        return Fail(args, ExitUsageError, "invalid_args", $"Usage: knews feeds {sub} <feed_id>");
                    }
                    var feed = db.GetFeedByIdOrPrefix(args.Positionals[2], out bool ambiguous);
                    if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Feed ID prefix matched multiple feeds.");
                    if (feed == null) return Fail(args, ExitNotFound, "not_found", $"Feed '{args.Positionals[2]}' not found.");

                    feed.IsEnabled = sub == "resume";
                    db.UpdateFeed(feed);

                    if (args.Json)
                    {
                        WriteJson(new { ok = true, action = sub, id = feed.Id, name = feed.Name, is_enabled = feed.IsEnabled });
                    }
                    else
                    {
                        Console.WriteLine($"{(feed.IsEnabled ? "Resumed" : "Paused")} {feed.Name}");
                    }
                    return ExitOk;
                }

                case "remove":
                case "delete":
                {
                    if (args.Positionals.Count < 3)
                    {
                        return Fail(args, ExitUsageError, "invalid_args", "Usage: knews feeds remove <feed_id> --yes");
                    }
                    if (!args.HasFlag("yes"))
                    {
                        return Fail(args, ExitUsageError, "confirmation_required", "Pass --yes to confirm removing a feed and its articles.");
                    }
                    var feed = db.GetFeedByIdOrPrefix(args.Positionals[2], out bool ambiguous);
                    if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Feed ID prefix matched multiple feeds.");
                    if (feed == null) return Fail(args, ExitNotFound, "not_found", $"Feed '{args.Positionals[2]}' not found.");

                    db.RemoveFeed(feed.Id);
                    if (args.Json)
                    {
                        WriteJson(new { ok = true, action = "removed", id = feed.Id, name = feed.Name });
                    }
                    else
                    {
                        Console.WriteLine($"Removed {feed.Name}");
                    }
                    return ExitOk;
                }

                default:
                    return Fail(args, ExitUsageError, "invalid_subcommand", $"Unknown feeds subcommand '{sub}'.");
            }
        }

        public static async Task<int> SyncAsync(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            string? targetFeedArg = args.GetOption("feed");
            int? maxAgeMins = args.GetIntOption("max-age");

            var allFeeds = db.GetFeedsWithCounts();
            List<NewsFeed> feedsToSync;

            if (!string.IsNullOrWhiteSpace(targetFeedArg))
            {
                var feed = db.GetFeedByIdOrPrefix(targetFeedArg, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Feed ID prefix matched multiple feeds.");
                if (feed == null) return Fail(args, ExitNotFound, "not_found", $"Feed '{targetFeedArg}' not found.");
                feedsToSync = new List<NewsFeed> { feed };
            }
            else
            {
                feedsToSync = allFeeds.Where(f => f.IsEnabled).ToList();
            }

            if (maxAgeMins.HasValue && maxAgeMins.Value > 0 && feedsToSync.Count > 0)
            {
                DateTime? newestSync = feedsToSync
                    .Where(f => f.LastUpdatedUtc.HasValue)
                    .Select(f => f.LastUpdatedUtc!.Value)
                    .DefaultIfEmpty()
                    .Max();
                if (newestSync != default && (DateTime.UtcNow - newestSync.Value).TotalMinutes < maxAgeMins.Value)
                {
                    if (args.Json)
                    {
                        WriteJson(new
                        {
                            ok = true,
                            skipped = true,
                            reason = "fresh_within_max_age",
                            last_sync_utc = newestSync,
                            feeds_synced = 0,
                            new_articles = 0
                        });
                    }
                    else
                    {
                        Console.WriteLine("Feeds are still fresh within --max-age; skipped sync.");
                    }
                    return ExitOk;
                }
            }

            var (syncedCount, newArticles, errors) = await ExecuteSyncAsync(feedsToSync, configService.Settings, db, ct).ConfigureAwait(false);
            db.PurgeExpiredArticles(configService.Settings.ArticleRetentionDays);

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    skipped = false,
                    feeds_synced = syncedCount,
                    new_articles = newArticles,
                    errors
                });
            }
            else
            {
                Console.WriteLine($"Synced {syncedCount} feed(s), {newArticles} new article(s), {errors.Count} error(s).");
            }
            return ExitOk;
        }

        private static async Task<(int Synced, int NewArticles, List<object> Errors)> ExecuteSyncAsync(
            List<NewsFeed> feeds,
            AppSettings settings,
            NewsDatabaseService db,
            CancellationToken ct)
        {
            var parser = new FeedParserService();
            int synced = 0;
            int totalNew = 0;
            var errors = new List<object>();

            using var gate = new SemaphoreSlim(4, 4);
            var lockObj = new object();

            var tasks = feeds.Select(async feed =>
            {
                await gate.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    var (incoming, etag, lastMod) = await parser.FetchAndParseFeedAsync(feed, ct).ConfigureAwait(false);
                    int inserted = db.MergeArticles(
                        feed.Id,
                        feed.Name,
                        incoming,
                        settings.MaxArticlesPerFeed,
                        settings.ArticleRetentionDays);

                    feed.LastUpdatedUtc = DateTime.UtcNow;
                    feed.LastEtag = etag;
                    feed.LastModifiedHeader = lastMod;
                    db.UpdateFeed(feed);

                    lock (lockObj)
                    {
                        synced++;
                        totalNew += inserted;
                    }
                }
                catch (Exception ex)
                {
                    lock (lockObj)
                    {
                        errors.Add(new { feed_id = feed.Id, feed_name = feed.Name, error = ex.Message });
                    }
                }
                finally
                {
                    gate.Release();
                }
            });

            await Task.WhenAll(tasks).ConfigureAwait(false);
            return (synced, totalNew, errors);
        }

        public static int List(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db)
        {
            db.Initialize();
            bool unreadOnly = args.HasFlag("unread");
            bool bookmarkedOnly = args.HasFlag("bookmarked");
            string? feedArg = args.GetOption("feed");
            string? catArg = args.GetOption("category");
            string sort = (args.GetOption("sort") ?? "recommended").Trim().ToLowerInvariant();
            string mode = RecommendationBalanceModes.Normalize(args.GetOption("mode") ?? configService.Settings.RecommendationBalance);
            int limit = Math.Clamp(args.GetIntOption("limit") ?? 25, 1, 500);
            bool plain = args.HasFlag("plain");

            string? resolvedFeedId = null;
            if (!string.IsNullOrWhiteSpace(feedArg))
            {
                var feed = db.GetFeedByIdOrPrefix(feedArg, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Feed ID prefix matched multiple feeds.");
                if (feed == null) return Fail(args, ExitNotFound, "not_found", $"Feed '{feedArg}' not found.");
                resolvedFeedId = feed.Id;
            }

            var feeds = db.GetFeedsWithCounts();
            var feedLookup = feeds.ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
            var enabledFeedIds = feeds.Where(f => f.IsEnabled).Select(f => f.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

            IEnumerable<NewsArticle> candidates = db.GetArticles(
                onlyUnread: unreadOnly ? true : null,
                onlyBookmarked: bookmarkedOnly ? true : null,
                feedId: resolvedFeedId);

            if (string.IsNullOrWhiteSpace(resolvedFeedId))
            {
                candidates = candidates.Where(a => enabledFeedIds.Contains(a.FeedId));
            }

            if (!string.IsNullOrWhiteSpace(catArg))
            {
                candidates = candidates.Where(a =>
                    feedLookup.TryGetValue(a.FeedId, out var f) &&
                    string.Equals(f.Category.ToString(), catArg.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            var filtered = candidates.ToList();
            List<RankedArticleResult> ranked;

            if (sort == "recommended" || sort == "rec")
            {
                using var telemetry = new TelemetryService(configService);
                using var recommender = new NewsRecommendationService(telemetry, configService);
                ranked = recommender.RankArticles(filtered, feedLookup, options: new RecommendationOptions
                {
                    BalanceMode = mode,
                    PrioritizeUnread = !unreadOnly && configService.Settings.RecommendationPrioritizeUnread,
                    EnableDiversityGuard = configService.Settings.RecommendationDiversityGuard
                });
            }
            else
            {
                IEnumerable<NewsArticle> ordered = sort switch
                {
                    "date" or "date_desc" => filtered.OrderByDescending(a => a.PublishedUtc),
                    "date_asc" => filtered.OrderBy(a => a.PublishedUtc),
                    "source" => filtered.OrderBy(a => a.FeedName, StringComparer.OrdinalIgnoreCase).ThenByDescending(a => a.PublishedUtc),
                    "title" => filtered.OrderBy(a => a.Title, StringComparer.OrdinalIgnoreCase),
                    _ => filtered.OrderByDescending(a => a.PublishedUtc)
                };
                ranked = ordered.Select(a => new RankedArticleResult { Article = a, Bucket = "none" }).ToList();
            }

            var slice = ranked.Take(limit).ToList();
            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    count = slice.Count,
                    total_matched = ranked.Count,
                    articles = slice.Select((r, idx) => ToArticleSummaryDto(r, idx + 1, feedLookup, plain))
                });
            }
            else
            {
                foreach (var r in slice)
                {
                    string readFlag = r.Article.IsRead ? " " : "*";
                    Console.WriteLine($"{r.Article.Id[..8]} [{readFlag}] [{r.Article.SummaryStatus,-6}] {r.Article.FeedName}: {r.Article.Title}");
                }
            }

            return ExitOk;
        }

        public static int Search(ParsedCliArgs args, NewsDatabaseService db)
        {
            db.Initialize();
            if (args.Positionals.Count < 2)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews search <query> [--unread] [--feed <id>] [--limit N]");
            }

            string query = args.Positionals[1];
            bool unreadOnly = args.HasFlag("unread");
            string? feedArg = args.GetOption("feed");
            int limit = Math.Clamp(args.GetIntOption("limit") ?? 25, 1, 500);
            bool plain = args.HasFlag("plain");

            string? resolvedFeedId = null;
            if (!string.IsNullOrWhiteSpace(feedArg))
            {
                var feed = db.GetFeedByIdOrPrefix(feedArg, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Feed ID prefix matched multiple feeds.");
                if (feed == null) return Fail(args, ExitNotFound, "not_found", $"Feed '{feedArg}' not found.");
                resolvedFeedId = feed.Id;
            }

            var feedLookup = db.GetFeedsWithCounts().ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
            var matches = db.SearchArticles(query, unreadOnly, resolvedFeedId, limit);

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    query,
                    count = matches.Count,
                    articles = matches.Select((a, idx) => ToArticleSummaryDto(new RankedArticleResult { Article = a, Bucket = "search" }, idx + 1, feedLookup, plain))
                });
            }
            else
            {
                foreach (var a in matches)
                {
                    Console.WriteLine($"{a.Id[..8]}  {a.FeedName}: {a.Title}");
                }
            }
            return ExitOk;
        }

        public static async Task<int> ReadAsync(ParsedCliArgs args, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            if (args.Positionals.Count < 2)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews read <article_id> [--fetch-full] [--mark-read] [--plain]");
            }

            var article = db.GetArticleByIdOrPrefix(args.Positionals[1], out bool ambiguous);
            if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Article ID prefix matched multiple articles.");
            if (article == null) return Fail(args, ExitNotFound, "not_found", $"Article '{args.Positionals[1]}' not found.");

            bool fetchFull = args.HasFlag("fetch-full");
            bool markRead = args.HasFlag("mark-read");
            bool plain = args.HasFlag("plain");

            if (fetchFull && !string.IsNullOrWhiteSpace(article.Url) && (article.ContentClean?.Length ?? 0) < 500)
            {
                try
                {
                    var parser = new FeedParserService();
                    string fetched = await parser.FetchFullArticleTextAsync(article.Url, ct).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(fetched) && fetched.Length > (article.ContentClean?.Length ?? 0))
                    {
                        article.ContentClean = fetched;
                        db.UpdateArticleContent(article.Id, fetched);
                    }
                }
                catch { }
            }

            if (markRead && !article.IsRead)
            {
                article.IsRead = true;
                db.SetArticleRead(article.Id, true);
            }

            var feedLookup = db.GetFeedsWithCounts().ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
            string category = feedLookup.TryGetValue(article.FeedId, out var f) ? f.Category.ToString() : "General";
            var links = LlmSummarizerService.ExtractArticleLinks(article);

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    article = new
                    {
                        id = article.Id,
                        feed_id = article.FeedId,
                        feed_name = article.FeedName,
                        category,
                        title = article.Title,
                        url = article.Url,
                        author = article.Author,
                        published_utc = article.PublishedUtc,
                        is_read = article.IsRead,
                        is_bookmarked = article.IsBookmarked,
                        estimated_reading_minutes = article.EstimatedReadingMinutes,
                        summary_status = article.SummaryStatus,
                        summary = article.Summary,
                        summary_plain = plain ? LlmSummarizerService.StripMarkdownToPlainText(article.Summary) : null,
                        content = article.ContentClean,
                        links = links.Select(l => new { text = l.Text, url = l.Url })
                    }
                });
            }
            else
            {
                Console.WriteLine($"{article.Title} ({article.FeedName})");
                Console.WriteLine(article.Url);
                Console.WriteLine();
                if (!string.IsNullOrWhiteSpace(article.Summary))
                {
                    Console.WriteLine("--- Summary ---");
                    Console.WriteLine(plain ? LlmSummarizerService.StripMarkdownToPlainText(article.Summary) : article.Summary);
                    Console.WriteLine();
                }
                Console.WriteLine(article.ContentClean);
            }

            return ExitOk;
        }

        public static int Mark(ParsedCliArgs args, NewsDatabaseService db)
        {
            db.Initialize();
            if (args.Positionals.Count < 3)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews mark <read|unread|bookmark|unbookmark> <id...>");
            }

            string action = args.Positionals[1].Trim().ToLowerInvariant();
            if (action is not ("read" or "unread" or "bookmark" or "unbookmark"))
            {
                return Fail(args, ExitUsageError, "invalid_action", $"Unknown mark action '{action}'. Use read, unread, bookmark, or unbookmark.");
            }

            var updatedIds = new List<string>();
            for (int i = 2; i < args.Positionals.Count; i++)
            {
                string rawId = args.Positionals[i];
                var article = db.GetArticleByIdOrPrefix(rawId, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", $"Article ID prefix '{rawId}' matched multiple articles.");
                if (article == null) return Fail(args, ExitNotFound, "not_found", $"Article '{rawId}' not found.");

                switch (action)
                {
                    case "read": db.SetArticleRead(article.Id, true); break;
                    case "unread": db.SetArticleRead(article.Id, false); break;
                    case "bookmark": db.SetArticleBookmark(article.Id, true); break;
                    case "unbookmark": db.SetArticleBookmark(article.Id, false); break;
                }
                updatedIds.Add(article.Id);
            }

            if (args.Json)
            {
                WriteJson(new { ok = true, action, count = updatedIds.Count, article_ids = updatedIds });
            }
            else
            {
                Console.WriteLine($"Marked {updatedIds.Count} article(s) as {action}.");
            }
            return ExitOk;
        }

        public static async Task<int> TopAsync(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            int count = Math.Clamp(args.GetIntOption("count") ?? 5, 1, 50);
            bool syncFlag = args.HasFlag("sync");
            int? maxAgeMins = args.GetIntOption("max-age");
            string mode = RecommendationBalanceModes.Normalize(args.GetOption("mode") ?? RecommendationBalanceModes.Focused);
            bool includeExplore = args.HasFlag("include-explore");
            bool includeRead = args.HasFlag("include-read");
            bool summarizeBg = args.HasFlag("summarize-bg");
            bool plain = args.HasFlag("plain");

            var feeds = db.GetFeedsWithCounts();
            var enabledFeeds = feeds.Where(f => f.IsEnabled).ToList();

            bool synced = false;
            int newArticles = 0;
            if (syncFlag || (maxAgeMins.HasValue && maxAgeMins.Value >= 0))
            {
                DateTime? newestSync = enabledFeeds
                    .Where(f => f.LastUpdatedUtc.HasValue)
                    .Select(f => f.LastUpdatedUtc!.Value)
                    .DefaultIfEmpty()
                    .Max();
                bool stale = syncFlag || newestSync == default || (DateTime.UtcNow - newestSync.Value).TotalMinutes >= maxAgeMins!.Value;
                if (stale && enabledFeeds.Count > 0)
                {
                    var (_, inserted, _) = await ExecuteSyncAsync(enabledFeeds, configService.Settings, db, ct).ConfigureAwait(false);
                    synced = true;
                    newArticles = inserted;
                    feeds = db.GetFeedsWithCounts();
                }
            }

            var feedLookup = feeds.ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
            var enabledIds = feeds.Where(f => f.IsEnabled).Select(f => f.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);

            var candidates = db.GetArticles(onlyUnread: includeRead ? null : true)
                .Where(a => enabledIds.Contains(a.FeedId))
                .ToList();

            using var telemetry = new TelemetryService(configService);
            using var recommender = new NewsRecommendationService(telemetry, configService);
            var profile = recommender.GetProfileSnapshot();

            var ranked = recommender.RankArticles(
                candidates,
                feedLookup,
                options: new RecommendationOptions
                {
                    BalanceMode = mode,
                    PrioritizeUnread = true,
                    EnableDiversityGuard = configService.Settings.RecommendationDiversityGuard
                });

            List<RankedArticleResult> selected;
            if (includeExplore)
            {
                selected = ranked.Take(count).ToList();
            }
            else
            {
                var nonExplore = ranked.Where(r => !string.Equals(r.Bucket, RecommendationBuckets.Explore, StringComparison.OrdinalIgnoreCase)).ToList();
                selected = (nonExplore.Count >= count ? nonExplore : ranked).Take(count).ToList();
            }

            int enqueued = 0;
            bool workerStarted = false;
            if (summarizeBg && selected.Count > 0)
            {
                var toQueue = new List<(string ArticleId, int Priority)>();
                for (int i = 0; i < selected.Count; i++)
                {
                    var art = selected[i].Article;
                    if (art.SummaryStatus == SummaryStatuses.None || art.SummaryStatus == SummaryStatuses.Failed)
                    {
                        toQueue.Add((art.Id, (selected.Count - i) * 10));
                        art.SummaryStatus = SummaryStatuses.Queued;
                    }
                }

                if (toQueue.Count > 0)
                {
                    enqueued = db.EnqueueSummaries(toQueue, force: false);
                    workerStarted = SummarizeWorker.SpawnDetached(configService.DataDirectory, args);
                }
            }

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    synced,
                    new_articles = newArticles,
                    mode,
                    unread_only = !includeRead,
                    recommendation_maturity = Math.Round(profile.Maturity, 3),
                    summarize_bg_enqueued = enqueued,
                    background_worker_started = workerStarted,
                    count = selected.Count,
                    articles = selected.Select((r, idx) => ToArticleSummaryDto(r, idx + 1, feedLookup, plain))
                });
            }
            else
            {
                for (int i = 0; i < selected.Count; i++)
                {
                    var a = selected[i].Article;
                    Console.WriteLine($"{i + 1}. [{a.Id[..8]}] ({a.FeedName}) {a.Title} [summary={a.SummaryStatus}]");
                }
            }

            return ExitOk;
        }

        public static async Task<int> SummaryAsync(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            if (args.Positionals.Count < 2)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews summary <article_id> [--wait] [--timeout 45] [--force] [--plain]");
            }

            var article = db.GetArticleByIdOrPrefix(args.Positionals[1], out bool ambiguous);
            if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Article ID prefix matched multiple articles.");
            if (article == null) return Fail(args, ExitNotFound, "not_found", $"Article '{args.Positionals[1]}' not found.");

            bool wait = args.HasFlag("wait");
            bool force = args.HasFlag("force");
            bool plain = args.HasFlag("plain");
            int timeoutSec = Math.Clamp(args.GetIntOption("timeout") ?? 45, 1, 600);

            if (article.SummaryStatus == SummaryStatuses.Ready && !force && !LlmSummarizerService.IsErrorPlaceholderSummary(article.Summary))
            {
                return EmitSummaryResult(args, article, plain, waited: false);
            }

            if (!wait)
            {
                return EmitSummaryResult(args, article, plain, waited: false);
            }

            // If currently queued or running (and not forced), wait for worker while bumping priority
            if (!force && (article.SummaryStatus == SummaryStatuses.Queued || article.SummaryStatus == SummaryStatuses.Running))
            {
                if (article.SummaryStatus == SummaryStatuses.Queued)
                {
                    db.BumpSummaryPriority(article.Id, 1000);
                    SummarizeWorker.SpawnDetached(configService.DataDirectory, args);
                }
                else if (article.SummaryStatus == SummaryStatuses.Running &&
                         (!article.SummaryWorkerPid.HasValue || !NewsDatabaseService.IsProcessAlive(article.SummaryWorkerPid.Value)))
                {
                    db.RequeueStaleOrDeadJob(article.Id, 1000);
                    SummarizeWorker.SpawnDetached(configService.DataDirectory, args);
                }

                DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSec);
                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    await Task.Delay(250, ct).ConfigureAwait(false);
                    var fresh = db.GetArticleByIdOrPrefix(article.Id, out _);
                    if (fresh == null) break;
                    article = fresh;

                    if (article.SummaryStatus == SummaryStatuses.Ready && !LlmSummarizerService.IsErrorPlaceholderSummary(article.Summary))
                    {
                        return EmitSummaryResult(args, article, plain, waited: true);
                    }
                    if (article.SummaryStatus == SummaryStatuses.Failed)
                    {
                        return Fail(args, ExitLlmUnavailable, "summary_failed", string.IsNullOrWhiteSpace(article.SummaryError) ? "Summarization failed." : article.SummaryError);
                    }

                    if (article.SummaryStatus == SummaryStatuses.Running &&
                        article.SummaryWorkerPid.HasValue &&
                        !NewsDatabaseService.IsProcessAlive(article.SummaryWorkerPid.Value))
                    {
                        db.RequeueStaleOrDeadJob(article.Id, 1000);
                        SummarizeWorker.SpawnDetached(configService.DataDirectory, args);
                    }
                }

                return Fail(args, ExitTimeout, "timeout", $"Timed out after {timeoutSec}s waiting for summary of '{article.Id}'.");
            }

            // Otherwise summarize inline right now
            var effectiveSettings = BuildEffectiveSettings(configService.Settings, args);
            if (effectiveSettings.IsAiDisabled)
            {
                return Fail(args, ExitLlmUnavailable, "ai_disabled", "AI features are currently disabled in Settings.");
            }

            bool fetchFull = args.HasFlag("fetch-full") || effectiveSettings.AutoFetchFullWebContent;
            bool allowStartLlama = args.HasFlag("start-llama");

            using var llamaManager = allowStartLlama ? new LlamaServerManager() : null;
            if (allowStartLlama && llamaManager != null &&
                (effectiveSettings.IsKerkenezEngine ||
                 string.Equals(effectiveSettings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase)))
            {
                bool started = await StartLocalLlamaIfNeededAsync(llamaManager, effectiveSettings, ct).ConfigureAwait(false);
                if (!started)
                {
                    string label = effectiveSettings.IsKerkenezEngine ? "Kerkenez Engine" : "llama-server";
                    db.FailSummaryJob(article.Id, $"Failed to start {label}.");
                    return Fail(args, ExitLlmUnavailable, "llm_unavailable", $"Failed to start {label} with --start-llama.");
                }
            }

            if (fetchFull && (article.ContentClean?.Length ?? 0) < 400 && !string.IsNullOrWhiteSpace(article.Url))
            {
                try
                {
                    var parser = new FeedParserService();
                    string full = await parser.FetchFullArticleTextAsync(article.Url, ct).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(full) && full.Length > (article.ContentClean?.Length ?? 0))
                    {
                        article.ContentClean = full;
                        db.UpdateArticleContent(article.Id, full);
                    }
                }
                catch { }
            }

            var summarizer = new LlmSummarizerService();
            string summary = await summarizer.SummarizeArticleAsync(
                article,
                effectiveSettings,
                ct,
                fastFailOnConnectionRefused: true).ConfigureAwait(false);

            if (LlmSummarizerService.IsErrorPlaceholderSummary(summary))
            {
                db.FailSummaryJob(article.Id, summary);
                return Fail(args, ExitLlmUnavailable, "llm_unavailable", summary);
            }

            db.CompleteSummaryJob(article.Id, summary);
            article.Summary = summary;
            article.SummaryStatus = SummaryStatuses.Ready;
            article.SummaryUpdatedUtc = DateTime.UtcNow;

            return EmitSummaryResult(args, article, plain, waited: true);
        }

        public static async Task<int> SummarizeAsync(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            if (args.Positionals.Count < 2)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews summarize <id...> [--bg] [--wait] [--force]");
            }

            var targets = new List<NewsArticle>();
            for (int i = 1; i < args.Positionals.Count; i++)
            {
                string rawId = args.Positionals[i];
                var art = db.GetArticleByIdOrPrefix(rawId, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", $"Article ID prefix '{rawId}' matched multiple articles.");
                if (art == null) return Fail(args, ExitNotFound, "not_found", $"Article '{rawId}' not found.");
                targets.Add(art);
            }

            bool bg = args.HasFlag("bg");
            bool force = args.HasFlag("force");
            bool plain = args.HasFlag("plain");

            if (bg)
            {
                var queueItems = targets
                    .Select((a, idx) => (a.Id, (targets.Count - idx) * 10))
                    .ToList();
                int enqueued = db.EnqueueSummaries(queueItems, force);
                bool started = enqueued > 0 && SummarizeWorker.SpawnDetached(configService.DataDirectory, args);

                if (args.Json)
                {
                    WriteJson(new
                    {
                        ok = true,
                        enqueued,
                        background_worker_started = started,
                        article_ids = targets.Select(t => t.Id)
                    });
                }
                else
                {
                    Console.WriteLine($"Queued {enqueued} article(s) for background summarization.");
                }
                return ExitOk;
            }

            var effectiveSettings = BuildEffectiveSettings(configService.Settings, args);
            if (effectiveSettings.IsAiDisabled)
            {
                return Fail(args, ExitLlmUnavailable, "ai_disabled", "AI features are currently disabled in Settings.");
            }

            bool allowStartLlama = args.HasFlag("start-llama");
            bool fetchFull = args.HasFlag("fetch-full") || effectiveSettings.AutoFetchFullWebContent;

            using var llamaManager = allowStartLlama ? new LlamaServerManager() : null;
            if (allowStartLlama && llamaManager != null &&
                (effectiveSettings.IsKerkenezEngine ||
                 string.Equals(effectiveSettings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase)))
            {
                bool ready = await StartLocalLlamaIfNeededAsync(llamaManager, effectiveSettings, ct).ConfigureAwait(false);
                if (!ready)
                {
                    string label = effectiveSettings.IsKerkenezEngine ? "Kerkenez Engine" : "llama-server";
                    return Fail(args, ExitLlmUnavailable, "llm_unavailable", $"Failed to start {label} with --start-llama.");
                }
            }

            var parser = new FeedParserService();
            var summarizer = new LlmSummarizerService();
            var results = new List<SummarizeItemDto>();

            foreach (var art in targets)
            {
                if (!force && art.SummaryStatus == SummaryStatuses.Ready && !LlmSummarizerService.IsErrorPlaceholderSummary(art.Summary))
                {
                    results.Add(new SummarizeItemDto
                    {
                        Id = art.Id,
                        Title = art.Title,
                        SummaryStatus = art.SummaryStatus,
                        Summary = art.Summary,
                        SummaryPlain = plain ? LlmSummarizerService.StripMarkdownToPlainText(art.Summary) : null
                    });
                    continue;
                }

                if (fetchFull && (art.ContentClean?.Length ?? 0) < 400 && !string.IsNullOrWhiteSpace(art.Url))
                {
                    try
                    {
                        string full = await parser.FetchFullArticleTextAsync(art.Url, ct).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(full) && full.Length > (art.ContentClean?.Length ?? 0))
                        {
                            art.ContentClean = full;
                            db.UpdateArticleContent(art.Id, full);
                        }
                    }
                    catch { }
                }

                string sum = await summarizer.SummarizeArticleAsync(art, effectiveSettings, ct, fastFailOnConnectionRefused: true).ConfigureAwait(false);
                if (LlmSummarizerService.IsErrorPlaceholderSummary(sum))
                {
                    db.FailSummaryJob(art.Id, sum);
                    return Fail(args, ExitLlmUnavailable, "llm_unavailable", sum);
                }

                db.CompleteSummaryJob(art.Id, sum);
                results.Add(new SummarizeItemDto
                {
                    Id = art.Id,
                    Title = art.Title,
                    SummaryStatus = SummaryStatuses.Ready,
                    Summary = sum,
                    SummaryPlain = plain ? LlmSummarizerService.StripMarkdownToPlainText(sum) : null
                });
            }

            if (args.Json)
            {
                WriteJson(new { ok = true, count = results.Count, results });
            }
            else
            {
                foreach (var r in results)
                {
                    Console.WriteLine($"=== {r.Title} ===");
                    Console.WriteLine(r.SummaryPlain ?? r.Summary);
                    Console.WriteLine();
                }
            }
            return ExitOk;
        }

        public static async Task<int> AskAsync(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db, CancellationToken ct)
        {
            db.Initialize();
            if (args.Positionals.Count < 3)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews ask <article_id> \"<question>\"");
            }

            var article = db.GetArticleByIdOrPrefix(args.Positionals[1], out bool ambiguous);
            if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", "Article ID prefix matched multiple articles.");
            if (article == null) return Fail(args, ExitNotFound, "not_found", $"Article '{args.Positionals[1]}' not found.");

            string question = string.Join(" ", args.Positionals.Skip(2)).Trim();
            if (string.IsNullOrWhiteSpace(question))
            {
                return Fail(args, ExitUsageError, "invalid_args", "Question cannot be empty.");
            }

            var effectiveSettings = BuildEffectiveSettings(configService.Settings, args);
            if (effectiveSettings.IsAiDisabled)
            {
                return Fail(args, ExitLlmUnavailable, "ai_disabled", "AI features are currently disabled in Settings.");
            }

            bool allowStartLlama = args.HasFlag("start-llama");
            using var llamaManager = allowStartLlama ? new LlamaServerManager() : null;
            if (allowStartLlama && llamaManager != null &&
                (effectiveSettings.IsKerkenezEngine ||
                 string.Equals(effectiveSettings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase)))
            {
                bool ready = await StartLocalLlamaIfNeededAsync(llamaManager, effectiveSettings, ct).ConfigureAwait(false);
                if (!ready)
                {
                    string label = effectiveSettings.IsKerkenezEngine ? "Kerkenez Engine" : "llama-server";
                    return Fail(args, ExitLlmUnavailable, "llm_unavailable", $"Failed to start {label} with --start-llama.");
                }
            }

            if ((args.HasFlag("fetch-full") || effectiveSettings.AutoFetchFullWebContent) &&
                (article.ContentClean?.Length ?? 0) < 400 &&
                !string.IsNullOrWhiteSpace(article.Url))
            {
                try
                {
                    var parser = new FeedParserService();
                    string full = await parser.FetchFullArticleTextAsync(article.Url, ct).ConfigureAwait(false);
                    if (!string.IsNullOrWhiteSpace(full) && full.Length > (article.ContentClean?.Length ?? 0))
                    {
                        article.ContentClean = full;
                        db.UpdateArticleContent(article.Id, full);
                    }
                }
                catch { }
            }

            var summarizer = new LlmSummarizerService();
            var res = await summarizer.AskAboutArticleChatStreamAsync(
                article,
                new[] { new AskMoreTurn { Question = question } },
                effectiveSettings,
                onVisibleTextUpdated: null,
                ct,
                fastFailOnConnectionRefused: true).ConfigureAwait(false);

            if (!res.Success)
            {
                return Fail(args, ExitLlmUnavailable, "llm_unavailable", res.Content);
            }

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    article_id = article.Id,
                    question,
                    answer = res.Content,
                    answer_plain = args.HasFlag("plain") ? LlmSummarizerService.StripMarkdownToPlainText(res.Content) : null
                });
            }
            else
            {
                Console.WriteLine(res.Content);
            }
            return ExitOk;
        }

        public static int Feedback(ParsedCliArgs args, ConfigService configService, NewsDatabaseService db)
        {
            db.Initialize();
            string? rawSignal = args.GetOption("signal");
            string? normalizedSignal = TelemetryAgentSignals.Normalize(rawSignal);
            if (args.Positionals.Count < 2 || normalizedSignal == null)
            {
                return Fail(args, ExitUsageError, "invalid_args", "Usage: knews feedback <id...> --signal <opened|summary-read|followup|dismissed|skipped> [--mark-read]");
            }

            var feedLookup = db.GetFeedsWithCounts().ToDictionary(f => f.Id, StringComparer.OrdinalIgnoreCase);
            bool markRead = args.HasFlag("mark-read");

            using var telemetry = new TelemetryService(configService);
            var recordedIds = new List<string>();

            for (int i = 1; i < args.Positionals.Count; i++)
            {
                string rawId = args.Positionals[i];
                var article = db.GetArticleByIdOrPrefix(rawId, out bool ambiguous);
                if (ambiguous) return Fail(args, ExitNotFound, "ambiguous_id", $"Article ID prefix '{rawId}' matched multiple articles.");
                if (article == null) return Fail(args, ExitNotFound, "not_found", $"Article '{rawId}' not found.");

                string cat = feedLookup.TryGetValue(article.FeedId, out var feed) ? feed.Category.ToString() : "General";
                telemetry.RecordAgentFeedback(article, cat, normalizedSignal);
                if (markRead && !article.IsRead)
                {
                    db.SetArticleRead(article.Id, true);
                }
                recordedIds.Add(article.Id);
            }

            telemetry.FlushSync();

            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    signal = normalizedSignal,
                    telemetry_enabled = telemetry.IsEnabled,
                    marked_read = markRead,
                    count = recordedIds.Count,
                    article_ids = recordedIds
                });
            }
            else
            {
                Console.WriteLine($"Recorded '{normalizedSignal}' feedback for {recordedIds.Count} article(s).");
            }
            return ExitOk;
        }

        private static int EmitSummaryResult(ParsedCliArgs args, NewsArticle article, bool plain, bool waited)
        {
            if (args.Json)
            {
                WriteJson(new
                {
                    ok = true,
                    waited,
                    id = article.Id,
                    title = article.Title,
                    feed_name = article.FeedName,
                    url = article.Url,
                    summary_status = article.SummaryStatus,
                    summary = article.Summary,
                    summary_plain = plain ? LlmSummarizerService.StripMarkdownToPlainText(article.Summary) : null,
                    summary_updated_utc = article.SummaryUpdatedUtc,
                    summary_error = string.IsNullOrWhiteSpace(article.SummaryError) ? null : article.SummaryError
                });
            }
            else
            {
                Console.WriteLine($"[{article.SummaryStatus}] {article.Title}");
                if (!string.IsNullOrWhiteSpace(article.Summary))
                {
                    Console.WriteLine(plain ? LlmSummarizerService.StripMarkdownToPlainText(article.Summary) : article.Summary);
                }
            }
            return ExitOk;
        }

        private static object ToArticleSummaryDto(RankedArticleResult r, int rank, Dictionary<string, NewsFeed> feedLookup, bool plain)
        {
            var a = r.Article;
            string category = feedLookup.TryGetValue(a.FeedId, out var feed) ? feed.Category.ToString() : "General";
            bool hasValidSummary = !LlmSummarizerService.IsErrorPlaceholderSummary(a.Summary);

            return new
            {
                rank,
                id = a.Id,
                feed_id = a.FeedId,
                feed_name = a.FeedName,
                category,
                title = a.Title,
                url = a.Url,
                author = string.IsNullOrWhiteSpace(a.Author) ? null : a.Author,
                published_utc = a.PublishedUtc,
                is_read = a.IsRead,
                is_bookmarked = a.IsBookmarked,
                estimated_reading_minutes = a.EstimatedReadingMinutes,
                bucket = r.Bucket,
                scores = r.Bucket is "none" or "search" ? null : new
                {
                    core = Math.Round(r.CoreScore, 4),
                    interest = Math.Round(r.InterestScore, 4),
                    freshness = Math.Round(r.FreshnessScore, 4),
                    explore = Math.Round(r.ExploreScore, 4)
                },
                summary_status = a.SummaryStatus,
                has_summary = hasValidSummary,
                summary = hasValidSummary ? a.Summary : null,
                summary_plain = (plain && hasValidSummary) ? LlmSummarizerService.StripMarkdownToPlainText(a.Summary) : null
            };
        }

        public static int Fail(ParsedCliArgs args, int exitCode, string code, string message)
        {
            if (args.Json)
            {
                Console.Error.WriteLine(JsonSerializer.Serialize(new { ok = false, code, error = message }, JsonErrorOptions));
            }
            else
            {
                Console.Error.WriteLine($"Error ({code}): {message}");
            }
            return exitCode;
        }

        private static void WriteJson(object payload)
        {
            Console.WriteLine(JsonSerializer.Serialize(payload, JsonOutOptions));
        }

        private sealed class SummarizeItemDto
        {
            public string Id { get; set; } = string.Empty;
            public string Title { get; set; } = string.Empty;
            public string SummaryStatus { get; set; } = string.Empty;
            public string Summary { get; set; } = string.Empty;
            public string? SummaryPlain { get; set; }
        }
    }
}
