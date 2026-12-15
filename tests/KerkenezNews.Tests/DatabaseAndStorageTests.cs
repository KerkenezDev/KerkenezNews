using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using KerkenezNews.Models;
using KerkenezNews.Services;
using Xunit;

namespace KerkenezNews.Tests
{
    public sealed class DatabaseAndStorageTests : IDisposable
    {
        private readonly string _tempDir;

        public DatabaseAndStorageTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "KerkenezNews_Tests_" + Guid.NewGuid().ToString("N"));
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

        [Fact]
        public void LegacyJsonFiles_MigrateLosslesslyToSqliteAndCreateBackups()
        {
            string feedsPath = Path.Combine(_tempDir, "feeds.json");
            string articlesPath = Path.Combine(_tempDir, "articles.dat");
            string dbPath = Path.Combine(_tempDir, "news.db");

            var feeds = new List<NewsFeed>
            {
                new NewsFeed
                {
                    Id = "feed-tech-1",
                    Name = "Tech Wire",
                    Url = "https://example.com/rss.xml",
                    Category = FeedCategory.Technology,
                    IsEnabled = true
                }
            };
            File.WriteAllText(feedsPath, JsonSerializer.Serialize(feeds));

            var articles = new List<NewsArticle>
            {
                new NewsArticle
                {
                    Id = "art-valid-sum",
                    FeedId = "feed-tech-1",
                    FeedName = "Tech Wire",
                    Title = "Chip Breakthrough",
                    Url = "https://example.com/chip",
                    ContentClean = "Comments",
                    Summary = "Summary:\n- New 2nm node ships.\n\n**Impact:** Faster local AI.",
                    IsBookmarked = true,
                    IsRead = false,
                    PublishedUtc = DateTime.UtcNow.AddHours(-1)
                },
                new NewsArticle
                {
                    Id = "art-orphan",
                    FeedId = "missing-feed-id",
                    FeedName = "Old Feed",
                    Title = "Legacy Orphan",
                    Url = "https://example.com/orphan",
                    ContentClean = "Full clean body",
                    Summary = "(Could not reach LLM backend: timeout)",
                    IsBookmarked = false,
                    IsRead = true,
                    PublishedUtc = DateTime.UtcNow.AddHours(-2)
                }
            };
            File.WriteAllText(articlesPath, JsonSerializer.Serialize(articles));

            var db = new NewsDatabaseService(dbPath, feedsPath, articlesPath);
            db.Initialize();

            // Idempotent second init
            db.Initialize();

            Assert.True(File.Exists(dbPath));
            Assert.False(File.Exists(feedsPath));
            Assert.False(File.Exists(articlesPath));
            Assert.True(File.Exists(feedsPath + ".migrated.bak"));
            Assert.True(File.Exists(articlesPath + ".migrated.bak"));

            var loadedFeeds = db.GetFeedsWithCounts();
            Assert.Equal(2, loadedFeeds.Count);

            var loadedArticles = db.GetArticles();
            Assert.Equal(2, loadedArticles.Count);

            var valid = loadedArticles.Single(a => a.Id == "art-valid-sum");
            Assert.Equal(string.Empty, valid.ContentClean);
            Assert.Equal(SummaryStatuses.Ready, valid.SummaryStatus);
            Assert.DoesNotContain("Summary:", valid.Summary);
            Assert.True(valid.IsBookmarked);

            var orphan = loadedArticles.Single(a => a.Id == "art-orphan");
            Assert.Equal(SummaryStatuses.None, orphan.SummaryStatus);
            Assert.True(orphan.IsRead);
        }

        [Fact]
        public void SummaryQueue_OrdersByPriority_BumpsAndRecoversDeadWorker()
        {
            string dbPath = Path.Combine(_tempDir, "news.db");
            var db = new NewsDatabaseService(dbPath);
            db.Initialize();

            var feed = db.GetFeedsWithCounts().First();
            var a1 = new NewsArticle { Id = "aaa11111", FeedId = feed.Id, FeedName = feed.Name, Title = "One", Url = "https://x/1", PublishedUtc = DateTime.UtcNow };
            var a2 = new NewsArticle { Id = "bbb22222", FeedId = feed.Id, FeedName = feed.Name, Title = "Two", Url = "https://x/2", PublishedUtc = DateTime.UtcNow };
            db.MergeArticles(feed.Id, feed.Name, new List<NewsArticle> { a1, a2 });

            int queued = db.EnqueueSummaries(new[] { (a1.Id, 10), (a2.Id, 20) });
            Assert.Equal(2, queued);

            // Bump a1 above a2
            db.BumpSummaryPriority(a1.Id, 500);

            var claimed1 = db.TryClaimNextSummaryJob(workerPid: 99999999, TimeSpan.FromMinutes(5));
            Assert.NotNull(claimed1);
            Assert.Equal(a1.Id, claimed1!.Id);
            Assert.Equal(SummaryStatuses.Running, claimed1.SummaryStatus);

            // Since PID 99999999 is not alive, another worker claim recovers it back to queued and picks it up
            var claimedRecovery = db.TryClaimNextSummaryJob(workerPid: Environment.ProcessId, TimeSpan.FromMinutes(5));
            Assert.NotNull(claimedRecovery);
            Assert.Equal(a1.Id, claimedRecovery!.Id);

            db.CompleteSummaryJob(a1.Id, "- Bullet 1\n\n**Impact:** Test");
            var updated1 = db.GetArticleByIdOrPrefix("aaa111", out bool ambig);
            Assert.False(ambig);
            Assert.NotNull(updated1);
            Assert.Equal(SummaryStatuses.Ready, updated1!.SummaryStatus);

            var claimed2 = db.TryClaimNextSummaryJob(workerPid: Environment.ProcessId, TimeSpan.FromMinutes(5));
            Assert.NotNull(claimed2);
            Assert.Equal(a2.Id, claimed2!.Id);

            db.FailSummaryJob(a2.Id, "LLM offline");
            var updated2 = db.GetArticleByIdOrPrefix(a2.Id, out _);
            Assert.Equal(SummaryStatuses.Failed, updated2!.SummaryStatus);
            Assert.Equal("LLM offline", updated2.SummaryError);
        }

        [Fact]
        public void ExternalWriter_DetectedByFeedStorageServiceDataVersion()
        {
            string dbPath = Path.Combine(_tempDir, "news.db");
            var dbExternal = new NewsDatabaseService(dbPath);
            dbExternal.Initialize();

            using var storage = new FeedStorageService(new NewsDatabaseService(dbPath));
            bool changedEvent = false;
            storage.ArticlesChanged += () => changedEvent = true;

            Assert.False(storage.RefreshIfExternallyModified());

            var feed = dbExternal.GetFeedsWithCounts().First();
            dbExternal.MergeArticles(feed.Id, feed.Name, new List<NewsArticle>
            {
                new NewsArticle { Id = "ext1", FeedId = feed.Id, FeedName = feed.Name, Title = "External Insert", Url = "https://ext/1" }
            });

            Assert.True(storage.RefreshIfExternallyModified());
            Assert.True(changedEvent);
            Assert.Contains(storage.GetArticles(), a => a.Id == "ext1");
        }

        [Fact]
        public void AgentFeedback_InfluencesRecommendations()
        {
            var configService = new ConfigService(_tempDir);
            using var telemetry = new TelemetryService(configService);

            var techFeed = new NewsFeed { Id = "f-tech", Name = "Tech", Category = FeedCategory.Technology, IsEnabled = true };
            var worldFeed = new NewsFeed { Id = "f-world", Name = "World", Category = FeedCategory.World, IsEnabled = true };

            var techSample = new NewsArticle
            {
                Id = "t1",
                FeedId = techFeed.Id,
                FeedName = techFeed.Name,
                Title = "Semiconductor GPU breakthrough",
                Url = "https://t/1",
                PublishedUtc = DateTime.UtcNow.AddHours(-1)
            };

            var worldSample = new NewsArticle
            {
                Id = "w1",
                FeedId = worldFeed.Id,
                FeedName = worldFeed.Name,
                Title = "Trade summit update",
                Url = "https://w/1",
                PublishedUtc = DateTime.UtcNow.AddHours(-1)
            };

            for (int i = 0; i < 4; i++)
            {
                Assert.True(telemetry.RecordAgentFeedback(techSample, FeedCategory.Technology.ToString(), "followup"));
                Assert.True(telemetry.RecordAgentFeedback(worldSample, FeedCategory.World.ToString(), "dismissed"));
            }
            telemetry.FlushSync();

            using var recommender = new NewsRecommendationService(telemetry, configService);
            var candidates = new List<NewsArticle>
            {
                new NewsArticle { Id = "cand-world", FeedId = worldFeed.Id, FeedName = worldFeed.Name, Title = "Trade summit talks", Url = "https://w/2", PublishedUtc = DateTime.UtcNow },
                new NewsArticle { Id = "cand-tech", FeedId = techFeed.Id, FeedName = techFeed.Name, Title = "New semiconductor GPU architecture", Url = "https://t/2", PublishedUtc = DateTime.UtcNow.AddMinutes(-5) }
            };
            var lookup = new Dictionary<string, NewsFeed> { [techFeed.Id] = techFeed, [worldFeed.Id] = worldFeed };

            var ranked = recommender.RankArticles(candidates, lookup, options: new RecommendationOptions { BalanceMode = RecommendationBalanceModes.Focused });
            Assert.Equal("cand-tech", ranked[0].Article.Id);
            Assert.True(ranked[0].InterestScore > ranked[1].InterestScore);
        }

        [Fact]
        public void KnewsInstaller_ChecksumParsingAndVerification_Works()
        {
            string tmpFile = Path.Combine(_tempDir, "knews.exe");
            byte[] payload = Encoding.UTF8.GetBytes("test-knews-binary-payload");
            File.WriteAllBytes(tmpFile, payload);
            string expectedHex = Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant();

            string manifest = $"{expectedHex}  knews.exe\n";
            Assert.Equal(expectedHex, KnewsInstallerService.ParseExpectedSha256(manifest));
            Assert.Null(KnewsInstallerService.ParseExpectedSha256($"{expectedHex}  other.exe"));
            Assert.True(KnewsInstallerService.VerifyFileSha256(tmpFile, expectedHex));
            Assert.False(KnewsInstallerService.VerifyFileSha256(tmpFile, new string('0', 64)));
            Assert.Equal(
                "https://github.com/KerkenezDev/KerkenezNews/releases/download/v1.1.0/knews.exe",
                KnewsInstallerService.BuildReleaseAssetUrl("1.1.0", "knews.exe"));
        }
    }
}
