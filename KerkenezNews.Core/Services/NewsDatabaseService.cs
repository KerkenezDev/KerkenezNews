using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.Data.Sqlite;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public sealed class SummaryQueueStats
    {
        public int None { get; init; }
        public int Queued { get; init; }
        public int Running { get; init; }
        public int Ready { get; init; }
        public int Failed { get; init; }
        public int Total => None + Queued + Running + Ready + Failed;
    }

    /// <summary>
    /// Thread-safe and multi-process-safe SQLite WAL persistence layer for KerkenezNews.
    /// Replaces whole-file JSON rewrites with row-level transactions so GUI, `knews` CLI,
    /// and detached `_summarize-worker` processes can operate concurrently without data loss.
    /// </summary>
    public sealed class NewsDatabaseService
    {
        private const string CurrentSchemaVersion = "1";
        private static readonly JsonSerializerOptions LegacyJsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        private readonly string _dbPath;
        private readonly string _legacyFeedsJsonPath;
        private readonly string _legacyArticlesDatPath;
        private readonly string _connectionString;
        private readonly object _initLock = new object();
        private bool _initialized;

        public string DatabasePath => _dbPath;

        public NewsDatabaseService(
            string? databasePath = null,
            string? legacyFeedsJsonPath = null,
            string? legacyArticlesDatPath = null)
        {
            _dbPath = string.IsNullOrWhiteSpace(databasePath)
                ? ConfigService.DatabaseFilePath
                : Path.GetFullPath(databasePath);

            string dir = Path.GetDirectoryName(_dbPath) ?? ConfigService.AppDataFolder;
            _legacyFeedsJsonPath = string.IsNullOrWhiteSpace(legacyFeedsJsonPath)
                ? Path.Combine(dir, "feeds.json")
                : Path.GetFullPath(legacyFeedsJsonPath);
            _legacyArticlesDatPath = string.IsNullOrWhiteSpace(legacyArticlesDatPath)
                ? Path.Combine(dir, "articles.dat")
                : Path.GetFullPath(legacyArticlesDatPath);

            var csb = new SqliteConnectionStringBuilder
            {
                DataSource = _dbPath,
                Mode = SqliteOpenMode.ReadWriteCreate,
                Pooling = false
            };
            _connectionString = csb.ToString();
        }

        public void Initialize()
        {
            if (_initialized) return;

            lock (_initLock)
            {
                if (_initialized) return;

                string? dir = Path.GetDirectoryName(_dbPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                string mutexName = BuildScopedMutexName("Local\\KerkenezNews_DbInit_", _dbPath);
                using var mutex = new Mutex(false, mutexName);
                bool acquired = false;
                try
                {
                    try
                    {
                        acquired = mutex.WaitOne(TimeSpan.FromSeconds(15));
                    }
                    catch (AbandonedMutexException)
                    {
                        acquired = true;
                    }

                    using var conn = OpenConnection(configureWal: true);
                    EnsureSchemaAndMigrateLocked(conn);
                    _initialized = true;
                }
                finally
                {
                    if (acquired)
                    {
                        try { mutex.ReleaseMutex(); } catch { }
                    }
                }
            }
        }

        public SqliteConnection OpenReadOnlySentinelConnection()
        {
            Initialize();
            var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "PRAGMA busy_timeout = 5000;";
            cmd.ExecuteNonQuery();
            return conn;
        }

        public static long ReadDataVersion(SqliteConnection sentinelConn)
        {
            using var cmd = sentinelConn.CreateCommand();
            cmd.CommandText = "PRAGMA data_version;";
            object? val = cmd.ExecuteScalar();
            return val != null && val != DBNull.Value ? Convert.ToInt64(val, CultureInfo.InvariantCulture) : 0L;
        }

        private SqliteConnection OpenConnection(bool configureWal = false)
        {
            var conn = new SqliteConnection(_connectionString);
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = configureWal
                ? "PRAGMA journal_mode = WAL; PRAGMA synchronous = NORMAL; PRAGMA busy_timeout = 5000; PRAGMA foreign_keys = ON;"
                : "PRAGMA busy_timeout = 5000; PRAGMA foreign_keys = ON;";
            cmd.ExecuteNonQuery();
            return conn;
        }

        private void EnsureSchemaAndMigrateLocked(SqliteConnection conn)
        {
            using var tx = conn.BeginTransaction();

            using (var ddl = conn.CreateCommand())
            {
                ddl.Transaction = tx;
                ddl.CommandText = @"
CREATE TABLE IF NOT EXISTS schema_meta (
    key TEXT PRIMARY KEY,
    value TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS feeds (
    id TEXT PRIMARY KEY,
    name TEXT NOT NULL,
    url TEXT NOT NULL,
    web_url TEXT NOT NULL DEFAULT '',
    category TEXT NOT NULL DEFAULT 'General',
    icon_url TEXT NOT NULL DEFAULT '',
    is_enabled INTEGER NOT NULL DEFAULT 1,
    last_updated_utc TEXT NULL,
    last_etag TEXT NULL,
    last_modified_header TEXT NULL,
    sort_order INTEGER NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS articles (
    id TEXT PRIMARY KEY,
    feed_id TEXT NOT NULL REFERENCES feeds(id) ON DELETE CASCADE,
    feed_name TEXT NOT NULL,
    title TEXT NOT NULL,
    url TEXT NOT NULL,
    author TEXT NOT NULL DEFAULT '',
    published_utc TEXT NOT NULL,
    created_utc TEXT NOT NULL,
    content_html TEXT NOT NULL DEFAULT '',
    content_clean TEXT NOT NULL DEFAULT '',
    summary TEXT NOT NULL DEFAULT '',
    summary_status TEXT NOT NULL DEFAULT 'none',
    summary_priority INTEGER NOT NULL DEFAULT 0,
    summary_updated_utc TEXT NULL,
    summary_error TEXT NOT NULL DEFAULT '',
    summary_worker_pid INTEGER NULL,
    priority INTEGER NOT NULL DEFAULT 2,
    is_read INTEGER NOT NULL DEFAULT 0,
    is_bookmarked INTEGER NOT NULL DEFAULT 0
);

CREATE INDEX IF NOT EXISTS idx_articles_feed_pub ON articles(feed_id, published_utc DESC);
CREATE INDEX IF NOT EXISTS idx_articles_read_pub ON articles(is_read, published_utc DESC);
CREATE INDEX IF NOT EXISTS idx_articles_url ON articles(url COLLATE NOCASE);
CREATE INDEX IF NOT EXISTS idx_articles_summary_queue ON articles(summary_status, summary_priority DESC, published_utc DESC);
";
                ddl.ExecuteNonQuery();
            }

            string? existingVersion = null;
            using (var check = conn.CreateCommand())
            {
                check.Transaction = tx;
                check.CommandText = "SELECT value FROM schema_meta WHERE key = 'schema_version' LIMIT 1;";
                existingVersion = check.ExecuteScalar() as string;
            }

            bool migratedLegacyFiles = false;
            if (string.IsNullOrWhiteSpace(existingVersion))
            {
                long existingFeedCount;
                using (var fc = conn.CreateCommand())
                {
                    fc.Transaction = tx;
                    fc.CommandText = "SELECT COUNT(*) FROM feeds;";
                    existingFeedCount = Convert.ToInt64(fc.ExecuteScalar(), CultureInfo.InvariantCulture);
                }

                if (existingFeedCount == 0)
                {
                    var feedsToInsert = LoadLegacyFeedsOrDefaults(out bool hadLegacyFeedsFile);
                    var feedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    var feedIdByName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                    for (int i = 0; i < feedsToInsert.Count; i++)
                    {
                        var f = feedsToInsert[i];
                        if (string.IsNullOrWhiteSpace(f.Id)) f.Id = Guid.NewGuid().ToString("N");
                        feedIds.Add(f.Id);
                        if (!string.IsNullOrWhiteSpace(f.Name) && !feedIdByName.ContainsKey(f.Name))
                        {
                            feedIdByName[f.Name] = f.Id;
                        }
                        InsertFeedInternal(conn, tx, f, i);
                    }

                    var legacyArticles = LoadLegacyArticles(out bool hadLegacyArticlesFile);
                    migratedLegacyFiles = hadLegacyFeedsFile || hadLegacyArticlesFile;

                    int nextLegacyFeedOrder = feedsToInsert.Count;
                    var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var a in legacyArticles)
                    {
                        if (string.IsNullOrWhiteSpace(a.Id)) a.Id = Guid.NewGuid().ToString("N");
                        if (string.Equals(a.ContentClean?.Trim(), "Comments", StringComparison.OrdinalIgnoreCase))
                        {
                            a.ContentClean = string.Empty;
                        }

                        if (!string.IsNullOrWhiteSpace(a.Summary))
                        {
                            a.Summary = LlmSummarizerService.CleanLlmSummary(a.Summary);
                        }

                        bool hasValidSummary = !LlmSummarizerService.IsErrorPlaceholderSummary(a.Summary);
                        a.SummaryStatus = hasValidSummary ? SummaryStatuses.Ready : SummaryStatuses.None;
                        a.SummaryUpdatedUtc = hasValidSummary ? DateTime.UtcNow : null;
                        a.SummaryError = hasValidSummary ? string.Empty : (a.Summary ?? string.Empty);

                        if (string.IsNullOrWhiteSpace(a.FeedId) || !feedIds.Contains(a.FeedId))
                        {
                            if (!string.IsNullOrWhiteSpace(a.FeedName) && feedIdByName.TryGetValue(a.FeedName, out string? mappedId))
                            {
                                a.FeedId = mappedId;
                            }
                            else
                            {
                                string orphanFeedId = string.IsNullOrWhiteSpace(a.FeedId)
                                    ? Guid.NewGuid().ToString("N")
                                    : a.FeedId;
                                string orphanName = string.IsNullOrWhiteSpace(a.FeedName) ? "Legacy Feed" : a.FeedName;
                                var placeholder = new NewsFeed
                                {
                                    Id = orphanFeedId,
                                    Name = orphanName,
                                    Url = string.Empty,
                                    Category = FeedCategory.Custom,
                                    IsEnabled = false
                                };
                                InsertFeedInternal(conn, tx, placeholder, nextLegacyFeedOrder++);
                                feedIds.Add(orphanFeedId);
                                if (!feedIdByName.ContainsKey(orphanName)) feedIdByName[orphanName] = orphanFeedId;
                                a.FeedId = orphanFeedId;
                            }
                        }

                        // Guard against duplicate primary keys in legacy JSON
                        if (!string.IsNullOrWhiteSpace(a.Url) && !seenUrls.Add(a.Url))
                        {
                            continue;
                        }

                        UpsertArticleInternal(conn, tx, a);
                    }
                }

                SetMetaInternal(conn, tx, "schema_version", CurrentSchemaVersion);
                if (migratedLegacyFiles)
                {
                    SetMetaInternal(conn, tx, "migrated_from_json_utc", FormatUtc(DateTime.UtcNow));
                }
            }

            tx.Commit();

            if (migratedLegacyFiles)
            {
                BackupLegacyFile(_legacyFeedsJsonPath);
                BackupLegacyFile(_legacyArticlesDatPath);
            }
        }

        private List<NewsFeed> LoadLegacyFeedsOrDefaults(out bool hadLegacyFile)
        {
            hadLegacyFile = false;
            try
            {
                if (File.Exists(_legacyFeedsJsonPath))
                {
                    hadLegacyFile = true;
                    string json = File.ReadAllText(_legacyFeedsJsonPath);
                    var list = JsonSerializer.Deserialize<List<NewsFeed>>(json, LegacyJsonOptions);
                    if (list != null && list.Count > 0)
                    {
                        return list;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[NewsDb] Legacy feeds.json read failed: {ex.Message}");
            }

            return DefaultFeedsProvider.GetCuratedDefaults();
        }

        private List<NewsArticle> LoadLegacyArticles(out bool hadLegacyFile)
        {
            hadLegacyFile = false;
            try
            {
                if (File.Exists(_legacyArticlesDatPath))
                {
                    hadLegacyFile = true;
                    string json = File.ReadAllText(_legacyArticlesDatPath);
                    var list = JsonSerializer.Deserialize<List<NewsArticle>>(json, LegacyJsonOptions);
                    if (list != null)
                    {
                        return list;
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[NewsDb] Legacy articles.dat read failed: {ex.Message}");
            }

            return new List<NewsArticle>();
        }

        private static void BackupLegacyFile(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string bakPath = path + ".migrated.bak";
                if (File.Exists(bakPath))
                {
                    bakPath = $"{path}.migrated.{DateTime.UtcNow:yyyyMMddHHmmss}.bak";
                }
                File.Move(path, bakPath);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"[NewsDb] Could not rename legacy file '{path}': {ex.Message}");
            }
        }

        public List<NewsFeed> GetFeedsWithCounts()
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT
    f.id, f.name, f.url, f.web_url, f.category, f.icon_url, f.is_enabled,
    f.last_updated_utc, f.last_etag, f.last_modified_header,
    COUNT(a.id) AS total_count,
    COALESCE(SUM(CASE WHEN a.is_read = 0 THEN 1 ELSE 0 END), 0) AS unread_count
FROM feeds f
LEFT JOIN articles a ON a.feed_id = f.id
GROUP BY f.id
ORDER BY f.sort_order ASC, f.name COLLATE NOCASE ASC;
";
            var list = new List<NewsFeed>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                Enum.TryParse<FeedCategory>(reader.GetString(4), ignoreCase: true, out var cat);
                list.Add(new NewsFeed
                {
                    Id = reader.GetString(0),
                    Name = reader.GetString(1),
                    Url = reader.GetString(2),
                    WebUrl = reader.GetString(3),
                    Category = cat,
                    IconUrl = reader.GetString(5),
                    IsEnabled = reader.GetInt64(6) != 0,
                    LastUpdatedUtc = ParseNullableUtc(reader.IsDBNull(7) ? null : reader.GetString(7)),
                    LastEtag = reader.IsDBNull(8) ? null : reader.GetString(8),
                    LastModifiedHeader = reader.IsDBNull(9) ? null : reader.GetString(9),
                    TotalArticlesCount = reader.GetInt32(10),
                    UnreadCount = reader.GetInt32(11)
                });
            }
            return list;
        }

        public NewsFeed? GetFeedByIdOrPrefix(string idOrPrefix, out bool isAmbiguous)
        {
            isAmbiguous = false;
            if (string.IsNullOrWhiteSpace(idOrPrefix)) return null;
            string needle = idOrPrefix.Trim();

            var feeds = GetFeedsWithCounts();
            var exact = feeds.FirstOrDefault(f => string.Equals(f.Id, needle, StringComparison.OrdinalIgnoreCase));
            if (exact != null) return exact;

            var prefixMatches = feeds.Where(f => f.Id.StartsWith(needle, StringComparison.OrdinalIgnoreCase)).ToList();
            if (prefixMatches.Count == 1) return prefixMatches[0];
            if (prefixMatches.Count > 1) { isAmbiguous = true; return null; }

            var nameMatches = feeds.Where(f => string.Equals(f.Name, needle, StringComparison.OrdinalIgnoreCase)).ToList();
            if (nameMatches.Count == 1) return nameMatches[0];
            if (nameMatches.Count > 1) { isAmbiguous = true; }
            return null;
        }

        public void AddFeed(NewsFeed feed)
        {
            if (feed == null) throw new ArgumentNullException(nameof(feed));
            if (string.IsNullOrWhiteSpace(feed.Id)) feed.Id = Guid.NewGuid().ToString("N");

            Initialize();
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction(System.Data.IsolationLevel.Serializable);

            int nextOrder = 0;
            using (var maxCmd = conn.CreateCommand())
            {
                maxCmd.Transaction = tx;
                maxCmd.CommandText = "SELECT COALESCE(MAX(sort_order), -1) + 1 FROM feeds;";
                nextOrder = Convert.ToInt32(maxCmd.ExecuteScalar(), CultureInfo.InvariantCulture);
            }

            InsertFeedInternal(conn, tx, feed, nextOrder);
            tx.Commit();
        }

        public void UpdateFeed(NewsFeed feed)
        {
            if (feed == null) throw new ArgumentNullException(nameof(feed));
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE feeds SET
    name = @name,
    url = @url,
    web_url = @webUrl,
    category = @category,
    icon_url = @iconUrl,
    is_enabled = @isEnabled,
    last_updated_utc = @lastUpdated,
    last_etag = @lastEtag,
    last_modified_header = @lastModified
WHERE id = @id;
";
            BindFeedParams(cmd, feed, sortOrder: 0);
            cmd.ExecuteNonQuery();
        }

        public bool RemoveFeed(string feedId)
        {
            if (string.IsNullOrWhiteSpace(feedId)) return false;
            Initialize();
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();
            using var delArticles = conn.CreateCommand();
            delArticles.Transaction = tx;
            delArticles.CommandText = "DELETE FROM articles WHERE feed_id = @id;";
            delArticles.Parameters.AddWithValue("@id", feedId);
            delArticles.ExecuteNonQuery();

            using var delFeed = conn.CreateCommand();
            delFeed.Transaction = tx;
            delFeed.CommandText = "DELETE FROM feeds WHERE id = @id;";
            delFeed.Parameters.AddWithValue("@id", feedId);
            int rows = delFeed.ExecuteNonQuery();
            tx.Commit();
            return rows > 0;
        }

        public List<NewsArticle> GetArticles(bool? onlyUnread = null, bool? onlyBookmarked = null, string? feedId = null)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();

            var clauses = new List<string>();
            if (onlyUnread == true) clauses.Add("is_read = 0");
            if (onlyBookmarked == true) clauses.Add("is_bookmarked = 1");
            if (!string.IsNullOrWhiteSpace(feedId))
            {
                clauses.Add("feed_id = @feedId");
                cmd.Parameters.AddWithValue("@feedId", feedId);
            }

            string where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
            cmd.CommandText = $@"
SELECT id, feed_id, feed_name, title, url, author, published_utc, created_utc,
       content_html, content_clean, summary, summary_status, summary_priority,
       summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
FROM articles
{where}
ORDER BY published_utc DESC;
";

            return ReadArticles(cmd);
        }

        public NewsArticle? GetArticleByIdOrPrefix(string idOrPrefix, out bool isAmbiguous)
        {
            isAmbiguous = false;
            if (string.IsNullOrWhiteSpace(idOrPrefix)) return null;
            string needle = idOrPrefix.Trim();

            Initialize();
            using var conn = OpenConnection();
            using (var exactCmd = conn.CreateCommand())
            {
                exactCmd.CommandText = @"
SELECT id, feed_id, feed_name, title, url, author, published_utc, created_utc,
       content_html, content_clean, summary, summary_status, summary_priority,
       summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
FROM articles WHERE id = @id COLLATE NOCASE LIMIT 1;";
                exactCmd.Parameters.AddWithValue("@id", needle);
                var exact = ReadArticles(exactCmd);
                if (exact.Count == 1) return exact[0];
            }

            using (var prefixCmd = conn.CreateCommand())
            {
                prefixCmd.CommandText = @"
SELECT id, feed_id, feed_name, title, url, author, published_utc, created_utc,
       content_html, content_clean, summary, summary_status, summary_priority,
       summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
FROM articles WHERE id LIKE @prefix COLLATE NOCASE LIMIT 2;";
                prefixCmd.Parameters.AddWithValue("@prefix", EscapeLikePrefix(needle) + "%");
                var matches = ReadArticles(prefixCmd);
                if (matches.Count == 1) return matches[0];
                if (matches.Count > 1) isAmbiguous = true;
            }

            return null;
        }

        public List<NewsArticle> SearchArticles(string query, bool unreadOnly = false, string? feedId = null, int limit = 25)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();

            var clauses = new List<string>();
            if (!string.IsNullOrWhiteSpace(query))
            {
                clauses.Add("(title LIKE @q COLLATE NOCASE OR content_clean LIKE @q COLLATE NOCASE OR summary LIKE @q COLLATE NOCASE OR feed_name LIKE @q COLLATE NOCASE)");
                cmd.Parameters.AddWithValue("@q", $"%{query.Trim()}%");
            }
            if (unreadOnly) clauses.Add("is_read = 0");
            if (!string.IsNullOrWhiteSpace(feedId))
            {
                clauses.Add("feed_id = @feedId");
                cmd.Parameters.AddWithValue("@feedId", feedId);
            }

            string where = clauses.Count > 0 ? "WHERE " + string.Join(" AND ", clauses) : string.Empty;
            cmd.CommandText = $@"
SELECT id, feed_id, feed_name, title, url, author, published_utc, created_utc,
       content_html, content_clean, summary, summary_status, summary_priority,
       summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
FROM articles
{where}
ORDER BY published_utc DESC
LIMIT @limit;
";
            cmd.Parameters.AddWithValue("@limit", Math.Clamp(limit, 1, 500));
            return ReadArticles(cmd);
        }

        public int MergeArticles(string feedId, string feedName, List<NewsArticle> incoming, int maxToKeep = 50, int retentionDays = 3)
        {
            if (incoming == null) incoming = new List<NewsArticle>();
            Initialize();

            int insertedCount = 0;
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            // Load lightweight existing index for matching Url/Title across all feeds (preserves original dedup semantics)
            var existingByUrl = new Dictionary<string, (string Id, string ContentClean)>(StringComparer.OrdinalIgnoreCase);
            var existingByTitle = new Dictionary<string, (string Id, string ContentClean)>(StringComparer.OrdinalIgnoreCase);

            using (var scanCmd = conn.CreateCommand())
            {
                scanCmd.Transaction = tx;
                scanCmd.CommandText = "SELECT id, url, title, content_clean FROM articles;";
                using var r = scanCmd.ExecuteReader();
                while (r.Read())
                {
                    string id = r.GetString(0);
                    string url = r.GetString(1);
                    string title = r.GetString(2);
                    string clean = r.GetString(3);
                    if (!string.IsNullOrWhiteSpace(url) && !existingByUrl.ContainsKey(url))
                        existingByUrl[url] = (id, clean);
                    if (!string.IsNullOrWhiteSpace(title) && !existingByTitle.ContainsKey(title))
                        existingByTitle[title] = (id, clean);
                }
            }

            foreach (var article in incoming)
            {
                if (article == null) continue;
                bool matched = false;
                (string Id, string ContentClean) match = default;

                if (!string.IsNullOrWhiteSpace(article.Url) && existingByUrl.TryGetValue(article.Url, out match))
                {
                    matched = true;
                }
                else if (!string.IsNullOrWhiteSpace(article.Title) && existingByTitle.TryGetValue(article.Title, out match))
                {
                    matched = true;
                }

                if (!matched)
                {
                    if (string.IsNullOrWhiteSpace(article.Id)) article.Id = Guid.NewGuid().ToString("N");
                    article.FeedId = feedId;
                    article.FeedName = feedName;
                    if (string.IsNullOrWhiteSpace(article.SummaryStatus))
                    {
                        article.SummaryStatus = !LlmSummarizerService.IsErrorPlaceholderSummary(article.Summary)
                            ? SummaryStatuses.Ready
                            : SummaryStatuses.None;
                    }
                    UpsertArticleInternal(conn, tx, article);
                    insertedCount++;

                    string existingClean = match.ContentClean ?? string.Empty;
                    string incomingClean = article.ContentClean ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(article.Url) && !existingByUrl.ContainsKey(article.Url))
                        existingByUrl[article.Url] = (article.Id, incomingClean);
                    if (!string.IsNullOrWhiteSpace(article.Title) && !existingByTitle.ContainsKey(article.Title))
                        existingByTitle[article.Title] = (article.Id, incomingClean);
                }
                else
                {
                    string existingClean = match.ContentClean ?? string.Empty;
                    string incomingClean = article.ContentClean ?? string.Empty;
                    if ((existingClean.Length < 150 || string.Equals(existingClean.Trim(), "Comments", StringComparison.OrdinalIgnoreCase)) &&
                        incomingClean.Length > existingClean.Length)
                    {
                        using var upd = conn.CreateCommand();
                        upd.Transaction = tx;
                        upd.CommandText = "UPDATE articles SET content_clean = @clean, content_html = @html WHERE id = @id;";
                        upd.Parameters.AddWithValue("@clean", incomingClean);
                        upd.Parameters.AddWithValue("@html", article.ContentHtml ?? string.Empty);
                        upd.Parameters.AddWithValue("@id", match.Id);
                        upd.ExecuteNonQuery();
                    }
                }
            }

            // 1. Time-based retention (preserve bookmarked articles)
            if (retentionDays > 0)
            {
                DateTime cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
                using var purgeCmd = conn.CreateCommand();
                purgeCmd.Transaction = tx;
                purgeCmd.CommandText = "DELETE FROM articles WHERE is_bookmarked = 0 AND published_utc < @cutoff;";
                purgeCmd.Parameters.AddWithValue("@cutoff", FormatUtc(cutoffUtc));
                purgeCmd.ExecuteNonQuery();
            }

            // 2. Count-based retention per feed (preserve bookmarked articles)
            if (maxToKeep > 0)
            {
                using var trimCmd = conn.CreateCommand();
                trimCmd.Transaction = tx;
                trimCmd.CommandText = @"
DELETE FROM articles
WHERE id IN (
    SELECT id FROM articles
    WHERE feed_id = @feedId
    ORDER BY published_utc DESC
    LIMIT -1 OFFSET @maxKeep
)
AND is_bookmarked = 0;
";
                trimCmd.Parameters.AddWithValue("@feedId", feedId);
                trimCmd.Parameters.AddWithValue("@maxKeep", maxToKeep);
                trimCmd.ExecuteNonQuery();
            }

            tx.Commit();
            return insertedCount;
        }

        public int PurgeExpiredArticles(int retentionDays)
        {
            if (retentionDays <= 0) return 0;
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "DELETE FROM articles WHERE is_bookmarked = 0 AND published_utc < @cutoff;";
            cmd.Parameters.AddWithValue("@cutoff", FormatUtc(DateTime.UtcNow.AddDays(-retentionDays)));
            return cmd.ExecuteNonQuery();
        }

        public void UpdateArticle(NewsArticle article)
        {
            if (article == null) throw new ArgumentNullException(nameof(article));
            Initialize();

            if (!LlmSummarizerService.IsErrorPlaceholderSummary(article.Summary))
            {
                article.SummaryStatus = SummaryStatuses.Ready;
                article.SummaryUpdatedUtc ??= DateTime.UtcNow;
                article.SummaryError = string.Empty;
                article.SummaryWorkerPid = null;
            }

            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();
            UpsertArticleInternal(conn, tx, article);
            tx.Commit();
        }

        public bool SetArticleRead(string articleId, bool isRead)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE articles SET is_read = @read WHERE id = @id;";
            cmd.Parameters.AddWithValue("@read", isRead ? 1 : 0);
            cmd.Parameters.AddWithValue("@id", articleId);
            return cmd.ExecuteNonQuery() > 0;
        }

        public bool SetArticleBookmark(string articleId, bool isBookmarked)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE articles SET is_bookmarked = @bm WHERE id = @id;";
            cmd.Parameters.AddWithValue("@bm", isBookmarked ? 1 : 0);
            cmd.Parameters.AddWithValue("@id", articleId);
            return cmd.ExecuteNonQuery() > 0;
        }

        public bool UpdateArticleContent(string articleId, string contentClean, string? contentHtml = null)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            if (contentHtml != null)
            {
                cmd.CommandText = "UPDATE articles SET content_clean = @clean, content_html = @html WHERE id = @id;";
                cmd.Parameters.AddWithValue("@html", contentHtml);
            }
            else
            {
                cmd.CommandText = "UPDATE articles SET content_clean = @clean WHERE id = @id;";
            }
            cmd.Parameters.AddWithValue("@clean", contentClean ?? string.Empty);
            cmd.Parameters.AddWithValue("@id", articleId);
            return cmd.ExecuteNonQuery() > 0;
        }

        public void MarkAllAsRead()
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE articles SET is_read = 1 WHERE is_read = 0;";
            cmd.ExecuteNonQuery();
        }

        public int EnqueueSummaries(IReadOnlyList<(string ArticleId, int Priority)> items, bool force = false)
        {
            if (items == null || items.Count == 0) return 0;
            Initialize();

            int enqueued = 0;
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();
            string nowStr = FormatUtc(DateTime.UtcNow);

            foreach (var (articleId, priority) in items)
            {
                if (string.IsNullOrWhiteSpace(articleId)) continue;
                using var cmd = conn.CreateCommand();
                cmd.Transaction = tx;
                if (force)
                {
                    cmd.CommandText = @"
UPDATE articles
SET summary_status = @queued,
    summary_priority = MAX(summary_priority, @prio),
    summary_updated_utc = @now,
    summary_error = '',
    summary_worker_pid = NULL
WHERE id = @id AND summary_status <> @running;";
                }
                else
                {
                    cmd.CommandText = @"
UPDATE articles
SET summary_status = @queued,
    summary_priority = MAX(summary_priority, @prio),
    summary_updated_utc = @now,
    summary_error = '',
    summary_worker_pid = NULL
WHERE id = @id AND summary_status IN (@none, @failed);";
                    cmd.Parameters.AddWithValue("@none", SummaryStatuses.None);
                    cmd.Parameters.AddWithValue("@failed", SummaryStatuses.Failed);
                }
                cmd.Parameters.AddWithValue("@queued", SummaryStatuses.Queued);
                cmd.Parameters.AddWithValue("@running", SummaryStatuses.Running);
                cmd.Parameters.AddWithValue("@prio", priority);
                cmd.Parameters.AddWithValue("@now", nowStr);
                cmd.Parameters.AddWithValue("@id", articleId);
                enqueued += cmd.ExecuteNonQuery();
            }

            tx.Commit();
            return enqueued;
        }

        public void BumpSummaryPriority(string articleId, int minPriority)
        {
            if (string.IsNullOrWhiteSpace(articleId)) return;
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE articles
SET summary_priority = MAX(summary_priority, @prio)
WHERE id = @id AND summary_status = @queued;";
            cmd.Parameters.AddWithValue("@prio", minPriority);
            cmd.Parameters.AddWithValue("@id", articleId);
            cmd.Parameters.AddWithValue("@queued", SummaryStatuses.Queued);
            cmd.ExecuteNonQuery();
        }

        public NewsArticle? TryClaimNextSummaryJob(int workerPid, TimeSpan staleThreshold)
        {
            Initialize();
            using var conn = OpenConnection();
            using var tx = conn.BeginTransaction();

            // 1. Recover stale or dead-worker running jobs
            var staleIds = new List<string>();
            DateTime cutoff = DateTime.UtcNow - staleThreshold;

            using (var scanRunning = conn.CreateCommand())
            {
                scanRunning.Transaction = tx;
                scanRunning.CommandText = "SELECT id, summary_worker_pid, summary_updated_utc FROM articles WHERE summary_status = @running;";
                scanRunning.Parameters.AddWithValue("@running", SummaryStatuses.Running);
                using var r = scanRunning.ExecuteReader();
                while (r.Read())
                {
                    string id = r.GetString(0);
                    int? pid = r.IsDBNull(1) ? null : r.GetInt32(1);
                    DateTime? updated = ParseNullableUtc(r.IsDBNull(2) ? null : r.GetString(2));

                    bool deadPid = pid.HasValue && pid.Value != workerPid && !IsProcessAlive(pid.Value);
                    bool timedOut = !updated.HasValue || updated.Value < cutoff;
                    if (deadPid || timedOut)
                    {
                        staleIds.Add(id);
                    }
                }
            }

            foreach (string staleId in staleIds)
            {
                using var requeue = conn.CreateCommand();
                requeue.Transaction = tx;
                requeue.CommandText = @"
UPDATE articles
SET summary_status = @queued,
    summary_worker_pid = NULL,
    summary_updated_utc = @now
WHERE id = @id AND summary_status = @running;";
                requeue.Parameters.AddWithValue("@queued", SummaryStatuses.Queued);
                requeue.Parameters.AddWithValue("@running", SummaryStatuses.Running);
                requeue.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
                requeue.Parameters.AddWithValue("@id", staleId);
                requeue.ExecuteNonQuery();
            }

            // 2. Claim highest-priority queued article
            NewsArticle? next = null;
            using (var selectCmd = conn.CreateCommand())
            {
                selectCmd.Transaction = tx;
                selectCmd.CommandText = @"
SELECT id, feed_id, feed_name, title, url, author, published_utc, created_utc,
       content_html, content_clean, summary, summary_status, summary_priority,
       summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
FROM articles
WHERE summary_status = @queued
ORDER BY summary_priority DESC, published_utc DESC
LIMIT 1;";
                selectCmd.Parameters.AddWithValue("@queued", SummaryStatuses.Queued);
                var list = ReadArticles(selectCmd);
                if (list.Count > 0) next = list[0];
            }

            if (next != null)
            {
                string nowStr = FormatUtc(DateTime.UtcNow);
                using var claimCmd = conn.CreateCommand();
                claimCmd.Transaction = tx;
                claimCmd.CommandText = @"
UPDATE articles
SET summary_status = @running,
    summary_worker_pid = @pid,
    summary_updated_utc = @now,
    summary_error = ''
WHERE id = @id;";
                claimCmd.Parameters.AddWithValue("@running", SummaryStatuses.Running);
                claimCmd.Parameters.AddWithValue("@pid", workerPid);
                claimCmd.Parameters.AddWithValue("@now", nowStr);
                claimCmd.Parameters.AddWithValue("@id", next.Id);
                claimCmd.ExecuteNonQuery();

                next.SummaryStatus = SummaryStatuses.Running;
                next.SummaryWorkerPid = workerPid;
                next.SummaryUpdatedUtc = DateTime.UtcNow;
                next.SummaryError = string.Empty;
            }

            tx.Commit();
            return next;
        }

        public void CompleteSummaryJob(string articleId, string summary)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE articles
SET summary = @summary,
    summary_status = @ready,
    summary_priority = 0,
    summary_updated_utc = @now,
    summary_error = '',
    summary_worker_pid = NULL
WHERE id = @id;";
            cmd.Parameters.AddWithValue("@summary", summary ?? string.Empty);
            cmd.Parameters.AddWithValue("@ready", SummaryStatuses.Ready);
            cmd.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
            cmd.Parameters.AddWithValue("@id", articleId);
            cmd.ExecuteNonQuery();
        }

        public void FailSummaryJob(string articleId, string error)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE articles
SET summary_status = @failed,
    summary_priority = 0,
    summary_updated_utc = @now,
    summary_error = @err,
    summary_worker_pid = NULL
WHERE id = @id;";
            cmd.Parameters.AddWithValue("@failed", SummaryStatuses.Failed);
            cmd.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
            cmd.Parameters.AddWithValue("@err", error ?? string.Empty);
            cmd.Parameters.AddWithValue("@id", articleId);
            cmd.ExecuteNonQuery();
        }

        public void RequeueStaleOrDeadJob(string articleId, int minPriority)
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
UPDATE articles
SET summary_status = @queued,
    summary_priority = MAX(summary_priority, @prio),
    summary_worker_pid = NULL,
    summary_updated_utc = @now
WHERE id = @id AND summary_status = @running;";
            cmd.Parameters.AddWithValue("@queued", SummaryStatuses.Queued);
            cmd.Parameters.AddWithValue("@running", SummaryStatuses.Running);
            cmd.Parameters.AddWithValue("@prio", minPriority);
            cmd.Parameters.AddWithValue("@now", FormatUtc(DateTime.UtcNow));
            cmd.Parameters.AddWithValue("@id", articleId);
            cmd.ExecuteNonQuery();
        }

        public SummaryQueueStats GetSummaryQueueStats()
        {
            Initialize();
            using var conn = OpenConnection();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT summary_status, COUNT(*) FROM articles GROUP BY summary_status;";

            int none = 0, queued = 0, running = 0, ready = 0, failed = 0;
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                string st = r.GetString(0);
                int cnt = r.GetInt32(1);
                switch (st)
                {
                    case SummaryStatuses.Queued: queued = cnt; break;
                    case SummaryStatuses.Running: running = cnt; break;
                    case SummaryStatuses.Ready: ready = cnt; break;
                    case SummaryStatuses.Failed: failed = cnt; break;
                    default: none += cnt; break;
                }
            }

            return new SummaryQueueStats
            {
                None = none,
                Queued = queued,
                Running = running,
                Ready = ready,
                Failed = failed
            };
        }

        public static bool IsProcessAlive(int pid)
        {
            if (pid <= 0) return false;
            try
            {
                using var proc = Process.GetProcessById(pid);
                return !proc.HasExited;
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch
            {
                return true;
            }
        }

        private static void InsertFeedInternal(SqliteConnection conn, SqliteTransaction tx, NewsFeed feed, int sortOrder)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT OR REPLACE INTO feeds (
    id, name, url, web_url, category, icon_url, is_enabled,
    last_updated_utc, last_etag, last_modified_header, sort_order
) VALUES (
    @id, @name, @url, @webUrl, @category, @iconUrl, @isEnabled,
    @lastUpdated, @lastEtag, @lastModified, @sortOrder
);";
            BindFeedParams(cmd, feed, sortOrder);
            cmd.ExecuteNonQuery();
        }

        private static void BindFeedParams(SqliteCommand cmd, NewsFeed feed, int sortOrder)
        {
            cmd.Parameters.AddWithValue("@id", feed.Id);
            cmd.Parameters.AddWithValue("@name", feed.Name ?? string.Empty);
            cmd.Parameters.AddWithValue("@url", feed.Url ?? string.Empty);
            cmd.Parameters.AddWithValue("@webUrl", feed.WebUrl ?? string.Empty);
            cmd.Parameters.AddWithValue("@category", feed.Category.ToString());
            cmd.Parameters.AddWithValue("@iconUrl", feed.IconUrl ?? string.Empty);
            cmd.Parameters.AddWithValue("@isEnabled", feed.IsEnabled ? 1 : 0);
            cmd.Parameters.AddWithValue("@lastUpdated", feed.LastUpdatedUtc.HasValue ? FormatUtc(feed.LastUpdatedUtc.Value) : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@lastEtag", (object?)feed.LastEtag ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@lastModified", (object?)feed.LastModifiedHeader ?? DBNull.Value);
            cmd.Parameters.AddWithValue("@sortOrder", sortOrder);
        }

        private static void UpsertArticleInternal(SqliteConnection conn, SqliteTransaction tx, NewsArticle a)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = @"
INSERT OR REPLACE INTO articles (
    id, feed_id, feed_name, title, url, author, published_utc, created_utc,
    content_html, content_clean, summary, summary_status, summary_priority,
    summary_updated_utc, summary_error, summary_worker_pid, priority, is_read, is_bookmarked
) VALUES (
    @id, @feedId, @feedName, @title, @url, @author, @pubUtc, @createdUtc,
    @contentHtml, @contentClean, @summary, @summaryStatus, @summaryPriority,
    @summaryUpdatedUtc, @summaryError, @summaryWorkerPid, @priority, @isRead, @isBookmarked
);";
            cmd.Parameters.AddWithValue("@id", a.Id);
            cmd.Parameters.AddWithValue("@feedId", a.FeedId ?? string.Empty);
            cmd.Parameters.AddWithValue("@feedName", a.FeedName ?? string.Empty);
            cmd.Parameters.AddWithValue("@title", a.Title ?? string.Empty);
            cmd.Parameters.AddWithValue("@url", a.Url ?? string.Empty);
            cmd.Parameters.AddWithValue("@author", a.Author ?? string.Empty);
            cmd.Parameters.AddWithValue("@pubUtc", FormatUtc(a.PublishedUtc));
            cmd.Parameters.AddWithValue("@createdUtc", FormatUtc(a.CreatedUtc));
            cmd.Parameters.AddWithValue("@contentHtml", a.ContentHtml ?? string.Empty);
            cmd.Parameters.AddWithValue("@contentClean", a.ContentClean ?? string.Empty);
            cmd.Parameters.AddWithValue("@summary", a.Summary ?? string.Empty);
            cmd.Parameters.AddWithValue("@summaryStatus", string.IsNullOrWhiteSpace(a.SummaryStatus) ? SummaryStatuses.None : a.SummaryStatus);
            cmd.Parameters.AddWithValue("@summaryPriority", a.SummaryPriority);
            cmd.Parameters.AddWithValue("@summaryUpdatedUtc", a.SummaryUpdatedUtc.HasValue ? FormatUtc(a.SummaryUpdatedUtc.Value) : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@summaryError", a.SummaryError ?? string.Empty);
            cmd.Parameters.AddWithValue("@summaryWorkerPid", a.SummaryWorkerPid.HasValue ? a.SummaryWorkerPid.Value : (object)DBNull.Value);
            cmd.Parameters.AddWithValue("@priority", a.Priority);
            cmd.Parameters.AddWithValue("@isRead", a.IsRead ? 1 : 0);
            cmd.Parameters.AddWithValue("@isBookmarked", a.IsBookmarked ? 1 : 0);
            cmd.ExecuteNonQuery();
        }

        private static List<NewsArticle> ReadArticles(SqliteCommand cmd)
        {
            var list = new List<NewsArticle>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new NewsArticle
                {
                    Id = r.GetString(0),
                    FeedId = r.GetString(1),
                    FeedName = r.GetString(2),
                    Title = r.GetString(3),
                    Url = r.GetString(4),
                    Author = r.GetString(5),
                    PublishedUtc = ParseUtcOrNow(r.GetString(6)),
                    CreatedUtc = ParseUtcOrNow(r.GetString(7)),
                    ContentHtml = r.GetString(8),
                    ContentClean = r.GetString(9),
                    Summary = r.GetString(10),
                    SummaryStatus = r.GetString(11),
                    SummaryPriority = r.GetInt32(12),
                    SummaryUpdatedUtc = ParseNullableUtc(r.IsDBNull(13) ? null : r.GetString(13)),
                    SummaryError = r.GetString(14),
                    SummaryWorkerPid = r.IsDBNull(15) ? null : r.GetInt32(15),
                    Priority = r.GetInt32(16),
                    IsRead = r.GetInt64(17) != 0,
                    IsBookmarked = r.GetInt64(18) != 0
                });
            }
            return list;
        }

        private static void SetMetaInternal(SqliteConnection conn, SqliteTransaction tx, string key, string value)
        {
            using var cmd = conn.CreateCommand();
            cmd.Transaction = tx;
            cmd.CommandText = "INSERT OR REPLACE INTO schema_meta (key, value) VALUES (@k, @v);";
            cmd.Parameters.AddWithValue("@k", key);
            cmd.Parameters.AddWithValue("@v", value);
            cmd.ExecuteNonQuery();
        }

        private static string FormatUtc(DateTime dt)
        {
            DateTime utc = dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
            return utc.ToString("O", CultureInfo.InvariantCulture);
        }

        private static DateTime ParseUtcOrNow(string raw)
        {
            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
            {
                return dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
            }
            return DateTime.UtcNow;
        }

        private static DateTime? ParseNullableUtc(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dt))
            {
                return dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
            }
            return null;
        }

        private static string EscapeLikePrefix(string value)
        {
            return value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
        }

        private static string BuildScopedMutexName(string prefix, string path)
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(path.ToLowerInvariant()));
            return prefix + Convert.ToHexString(hash, 0, 8);
        }
    }
}
