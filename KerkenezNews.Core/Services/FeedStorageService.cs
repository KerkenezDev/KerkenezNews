using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class FeedStorageService : IDisposable
    {
        private readonly NewsDatabaseService _db;
        private readonly object _lock = new object();

        private SqliteConnection? _sentinelConn;
        private long _lastDataVersion;
        private bool _disposed;

        private List<NewsFeed> _feeds = new List<NewsFeed>();
        private List<NewsArticle> _articles = new List<NewsArticle>();

        public NewsDatabaseService Database => _db;

        public event Action? FeedsChanged;
        public event Action? ArticlesChanged;
        public event Action<NewsArticle>? ArticleUpdated;

        public FeedStorageService() : this((NewsDatabaseService?)null)
        {
        }

        public FeedStorageService(NewsDatabaseService? database)
        {
            _db = database ?? new NewsDatabaseService();
            _db.Initialize();

            try
            {
                _sentinelConn = _db.OpenReadOnlySentinelConnection();
                _lastDataVersion = NewsDatabaseService.ReadDataVersion(_sentinelConn);
            }
            catch
            {
                _sentinelConn = null;
                _lastDataVersion = 0;
            }

            ReloadFromDatabaseLocked();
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
                _feeds = _db.GetFeedsWithCounts();
                SyncDataVersionLocked();
            }
        }

        public void SaveFeeds()
        {
            lock (_lock)
            {
                foreach (var feed in _feeds)
                {
                    _db.UpdateFeed(feed);
                }
                _feeds = _db.GetFeedsWithCounts();
                SyncDataVersionLocked();
            }
            FeedsChanged?.Invoke();
        }

        public void AddFeed(NewsFeed feed)
        {
            lock (_lock)
            {
                _db.AddFeed(feed);
                _feeds = _db.GetFeedsWithCounts();
                SyncDataVersionLocked();
            }
            FeedsChanged?.Invoke();
        }

        public void UpdateFeed(NewsFeed feed)
        {
            lock (_lock)
            {
                _db.UpdateFeed(feed);
                _feeds = _db.GetFeedsWithCounts();
                SyncDataVersionLocked();
            }
            FeedsChanged?.Invoke();
        }

        public void RemoveFeed(string feedId)
        {
            lock (_lock)
            {
                _db.RemoveFeed(feedId);
                ReloadFromDatabaseLocked();
                SyncDataVersionLocked();
            }
            FeedsChanged?.Invoke();
            ArticlesChanged?.Invoke();
        }

        public void LoadArticles()
        {
            lock (_lock)
            {
                ReloadFromDatabaseLocked();
                SyncDataVersionLocked();
            }
        }

        public void SaveArticles()
        {
            lock (_lock)
            {
                foreach (var article in _articles)
                {
                    _db.UpdateArticle(article);
                }
                ReloadFromDatabaseLocked();
                SyncDataVersionLocked();
            }
            ArticlesChanged?.Invoke();
        }

        public int MergeArticles(string feedId, string feedName, List<NewsArticle> incoming, int maxToKeep = 50, int retentionDays = 3)
        {
            int inserted;
            lock (_lock)
            {
                inserted = _db.MergeArticles(feedId, feedName, incoming, maxToKeep, retentionDays);
                ReloadFromDatabaseLocked();
                SyncDataVersionLocked();
            }
            ArticlesChanged?.Invoke();
            return inserted;
        }

        public int PurgeExpiredArticles(int retentionDays)
        {
            if (retentionDays <= 0) return 0;
            int removed;
            lock (_lock)
            {
                removed = _db.PurgeExpiredArticles(retentionDays);
                if (removed > 0)
                {
                    ReloadFromDatabaseLocked();
                }
                SyncDataVersionLocked();
            }

            if (removed > 0)
            {
                ArticlesChanged?.Invoke();
            }
            return removed;
        }

        public void UpdateArticle(NewsArticle article)
        {
            lock (_lock)
            {
                _db.UpdateArticle(article);
                int idx = _articles.FindIndex(a => a.Id == article.Id);
                if (idx >= 0)
                {
                    _articles[idx] = article;
                }
                else
                {
                    _articles.Insert(0, article);
                }
                _feeds = _db.GetFeedsWithCounts();
                SyncDataVersionLocked();
            }
            ArticleUpdated?.Invoke(article);
        }

        public void MarkAllAsRead()
        {
            lock (_lock)
            {
                _db.MarkAllAsRead();
                ReloadFromDatabaseLocked();
                SyncDataVersionLocked();
            }
            ArticlesChanged?.Invoke();
        }

        /// <summary>
        /// Checks SQLite PRAGMA data_version on a persistent sentinel connection so external writes
        /// (e.g. from `knews` CLI or `_summarize-worker`) are surfaced automatically in the UI.
        /// </summary>
        public bool RefreshIfExternallyModified()
        {
            if (_disposed || _sentinelConn == null) return false;

            bool changed = false;
            lock (_lock)
            {
                if (_disposed || _sentinelConn == null) return false;
                try
                {
                    long currentVersion = NewsDatabaseService.ReadDataVersion(_sentinelConn);
                    if (currentVersion != _lastDataVersion)
                    {
                        _lastDataVersion = currentVersion;
                        ReloadFromDatabaseLocked();
                        changed = true;
                    }
                }
                catch
                {
                    return false;
                }
            }

            if (changed)
            {
                FeedsChanged?.Invoke();
                ArticlesChanged?.Invoke();
            }

            return changed;
        }

        private void ReloadFromDatabaseLocked()
        {
            _feeds = _db.GetFeedsWithCounts();
            _articles = _db.GetArticles();
        }

        private void SyncDataVersionLocked()
        {
            if (_sentinelConn == null) return;
            try
            {
                _lastDataVersion = NewsDatabaseService.ReadDataVersion(_sentinelConn);
            }
            catch { }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;
                try { _sentinelConn?.Dispose(); } catch { }
                _sentinelConn = null;
            }
        }
    }
}
