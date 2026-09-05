using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class FeedStorageService
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private readonly string _feedsPath;
        private readonly string _articlesPath;
        private readonly object _lock = new object();

        private List<NewsFeed> _feeds = new List<NewsFeed>();
        private List<NewsArticle> _articles = new List<NewsArticle>();

        public event Action? FeedsChanged;
        public event Action? ArticlesChanged;
        public event Action<NewsArticle>? ArticleUpdated;

        public FeedStorageService()
        {
            _feedsPath = ConfigService.FeedsFilePath;
            _articlesPath = ConfigService.ArticlesFilePath;

            LoadFeeds();
            LoadArticles();
        }

        public IReadOnlyList<NewsFeed> GetFeeds()
        {
            lock (_lock)
            {
                return _feeds.ToList();
            }
        }

        public IReadOnlyList<NewsArticle> GetArticles()
        {
            lock (_lock)
            {
                return _articles.ToList();
            }
        }

        public void LoadFeeds()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(_feedsPath))
                    {
                        string json = File.ReadAllText(_feedsPath);
                        var list = JsonSerializer.Deserialize<List<NewsFeed>>(json, JsonOptions);
                        if (list != null && list.Count > 0)
                        {
                            _feeds = list;
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[FeedStorage] Error loading feeds: {ex.Message}");
                }

                // Seed defaults on first run
                _feeds = DefaultFeedsProvider.GetCuratedDefaults();
                SaveFeedsInternal();
            }
        }

        public void SaveFeeds()
        {
            lock (_lock)
            {
                SaveFeedsInternal();
            }
            FeedsChanged?.Invoke();
        }

        private void SaveFeedsInternal()
        {
            try
            {
                string dir = Path.GetDirectoryName(_feedsPath)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(_feeds, JsonOptions);
                File.WriteAllText(_feedsPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedStorage] Error saving feeds: {ex.Message}");
            }
        }

        public void AddFeed(NewsFeed feed)
        {
            lock (_lock)
            {
                _feeds.Add(feed);
                SaveFeedsInternal();
            }
            FeedsChanged?.Invoke();
        }

        public void UpdateFeed(NewsFeed feed)
        {
            lock (_lock)
            {
                int idx = _feeds.FindIndex(f => f.Id == feed.Id);
                if (idx >= 0)
                {
                    _feeds[idx] = feed;
                    SaveFeedsInternal();
                }
            }
            FeedsChanged?.Invoke();
        }

        public void RemoveFeed(string feedId)
        {
            lock (_lock)
            {
                _feeds.RemoveAll(f => f.Id == feedId);
                _articles.RemoveAll(a => a.FeedId == feedId);
                SaveFeedsInternal();
                SaveArticlesInternal();
            }
            FeedsChanged?.Invoke();
            ArticlesChanged?.Invoke();
        }

        public void LoadArticles()
        {
            lock (_lock)
            {
                try
                {
                    if (File.Exists(_articlesPath))
                    {
                        string json = File.ReadAllText(_articlesPath);
                        var list = JsonSerializer.Deserialize<List<NewsArticle>>(json, JsonOptions);
                        if (list != null)
                        {
                            // Self-healing: sanitize legacy items where ContentClean is literally "Comments" or Summary starts with "Summary:"
                            foreach (var a in list)
                            {
                                if (string.Equals(a.ContentClean?.Trim(), "Comments", StringComparison.OrdinalIgnoreCase))
                                {
                                    a.ContentClean = string.Empty;
                                }

                                if (!string.IsNullOrWhiteSpace(a.Summary))
                                {
                                    a.Summary = LlmSummarizerService.CleanLlmSummary(a.Summary);
                                }
                            }

                            _articles = list;
                            UpdateFeedCounts();
                            return;
                        }
                    }
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[FeedStorage] Error loading articles: {ex.Message}");
                }

                _articles = new List<NewsArticle>();
            }
        }

        public void SaveArticles()
        {
            lock (_lock)
            {
                SaveArticlesInternal();
            }
            ArticlesChanged?.Invoke();
        }

        private void SaveArticlesInternal()
        {
            try
            {
                string dir = Path.GetDirectoryName(_articlesPath)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json = JsonSerializer.Serialize(_articles, JsonOptions);
                File.WriteAllText(_articlesPath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedStorage] Error saving articles: {ex.Message}");
            }
        }

        public void MergeArticles(string feedId, string feedName, List<NewsArticle> incoming, int maxToKeep = 50, int retentionDays = 3)
        {
            lock (_lock)
            {
                foreach (var article in incoming)
                {
                    var existing = _articles.FirstOrDefault(a =>
                        string.Equals(a.Url, article.Url, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(a.Title, article.Title, StringComparison.OrdinalIgnoreCase));

                    if (existing == null)
                    {
                        article.FeedId = feedId;
                        article.FeedName = feedName;
                        _articles.Add(article);
                    }
                    else
                    {
                        // Preserve existing.Summary so once summaried, it stays summaried!
                        // If existing article has almost no text (or previously set to empty/comments) and incoming has more, update it!
                        if ((existing.ContentClean.Length < 150 || string.Equals(existing.ContentClean.Trim(), "Comments", StringComparison.OrdinalIgnoreCase)) &&
                            article.ContentClean.Length > existing.ContentClean.Length)
                        {
                            existing.ContentClean = article.ContentClean;
                            existing.ContentHtml = article.ContentHtml;
                        }
                    }
                }

                // 1. Time-based retention: Purge articles older than retentionDays (e.g. 3 days), keeping bookmarked articles permanently
                if (retentionDays > 0)
                {
                    DateTime cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
                    _articles.RemoveAll(a => !a.IsBookmarked && a.PublishedUtc < cutoffUtc);
                }

                // 2. Count-based retention: Trim to maxToKeep per feed while keeping bookmarked articles
                var feedArticles = _articles
                    .Where(a => a.FeedId == feedId)
                    .OrderByDescending(a => a.PublishedUtc)
                    .ToList();

                if (feedArticles.Count > maxToKeep)
                {
                    var toRemove = feedArticles
                        .Skip(maxToKeep)
                        .Where(a => !a.IsBookmarked)
                        .Select(a => a.Id)
                        .ToHashSet();

                    _articles.RemoveAll(a => toRemove.Contains(a.Id));
                }

                UpdateFeedCounts();
                SaveArticlesInternal();
            }
            ArticlesChanged?.Invoke();
        }

        public int PurgeExpiredArticles(int retentionDays)
        {
            if (retentionDays <= 0) return 0;
            lock (_lock)
            {
                DateTime cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
                int removed = _articles.RemoveAll(a => !a.IsBookmarked && a.PublishedUtc < cutoffUtc);
                if (removed > 0)
                {
                    UpdateFeedCounts();
                    SaveArticlesInternal();
                    ArticlesChanged?.Invoke();
                }
                return removed;
            }
        }

        public void UpdateArticle(NewsArticle article)
        {
            lock (_lock)
            {
                int idx = _articles.FindIndex(a => a.Id == article.Id);
                if (idx >= 0)
                {
                    _articles[idx] = article;
                    UpdateFeedCounts();
                    SaveArticlesInternal();
                }
            }
            ArticleUpdated?.Invoke(article);
        }

        public void MarkAllAsRead()
        {
            lock (_lock)
            {
                foreach (var a in _articles)
                {
                    a.IsRead = true;
                }
                UpdateFeedCounts();
                SaveArticlesInternal();
            }
            ArticlesChanged?.Invoke();
        }

        private void UpdateFeedCounts()
        {
            foreach (var feed in _feeds)
            {
                var articles = _articles.Where(a => a.FeedId == feed.Id).ToList();
                feed.TotalArticlesCount = articles.Count;
                feed.UnreadCount = articles.Count(a => !a.IsRead);
            }
        }
    }
}
