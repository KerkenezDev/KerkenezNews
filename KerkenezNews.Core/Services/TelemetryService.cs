using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    /// <summary>
    /// Coordinates high-signal implicit interaction tracking, active dwell measurement,
    /// noise filtering, batch buffering, and encrypted persistence for future recommendation algorithms.
    /// </summary>
    public sealed class TelemetryService : IDisposable
    {
        private const int FlushBatchThreshold = 15;
        private const int MaxBufferCapacity = 500;
        private const int PeriodicFlushIntervalMs = 60_000;

        private readonly ConfigService _configService;
        private readonly TelemetryCryptoService _crypto;
        private readonly TelemetryStorageService _storage;
        private readonly IProgress<string>? _logger;
        private readonly string _sessionId = Guid.NewGuid().ToString("N");

        private readonly object _stateLock = new object();
        private readonly object _bufferLock = new object();
        private readonly List<TelemetryEvent> _pendingEvents = new List<TelemetryEvent>();
        private readonly HashSet<string> _visitedArticleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _emittedSkipArticleIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, DetachedAskMoreState> _detachedAskMore = new Dictionary<string, DetachedAskMoreState>(StringComparer.OrdinalIgnoreCase);

        private ActiveVisitState? _activeVisit;
        private System.Threading.Timer? _flushTimer;
        private int _isFlushing;
        private bool _disposed;

        public string SessionId => _sessionId;
        public bool IsEnabled => !_disposed && _configService.Settings.EnableLocalTelemetry && _crypto.IsAvailable;
        public string KeyFilePath => _crypto.KeyFilePath;
        public string TelemetryDirectoryPath => _storage.TelemetryDirectoryPath;

        public event Action<TelemetryEvent>? EventRecorded;
        public event Action? TelemetryCleared;

        public TelemetryService(
            ConfigService configService,
            IProgress<string>? logger = null,
            string? keyFilePath = null,
            string? telemetryDirPath = null)
        {
            _configService = configService ?? throw new ArgumentNullException(nameof(configService));
            _logger = logger;
            _crypto = new TelemetryCryptoService(keyFilePath ?? _configService.InstanceTelemetryKeyFilePath, logger);
            _storage = new TelemetryStorageService(_crypto, telemetryDirPath ?? _configService.InstanceTelemetryDirectoryPath, logger);

            try
            {
                int purged = _storage.PurgeExpiredFiles(_configService.Settings.TelemetryRetentionDays);
                if (purged > 0)
                {
                    _logger?.Report($"[Telemetry] Purged {purged} expired monthly telemetry file(s).");
                }
            }
            catch { }

            _configService.SettingsChanged += OnSettingsChanged;
            _flushTimer = new System.Threading.Timer(OnPeriodicFlushTick, null, PeriodicFlushIntervalMs, Timeout.Infinite);

            if (_configService.Settings.EnableLocalTelemetry && _crypto.IsAvailable)
            {
                _logger?.Report("[Telemetry] Local encrypted telemetry initialized (AES-256-GCM + DPAPI).");
            }
        }

        private void OnSettingsChanged()
        {
            if (_disposed) return;

            if (!_configService.Settings.EnableLocalTelemetry)
            {
                lock (_stateLock)
                {
                    _activeVisit = null;
                    _detachedAskMore.Clear();
                }
                lock (_bufferLock)
                {
                    _pendingEvents.Clear();
                }
                return;
            }

            _storage.PurgeExpiredFiles(_configService.Settings.TelemetryRetentionDays);
        }

        public void BeginArticleVisit(
            NewsArticle article,
            int listPosition,
            int displayedListSize,
            bool wasUnreadOnOpen,
            TelemetryFilterContext filterContext,
            string feedCategory,
            bool isLoadingContent,
            bool wasSummaryVisible,
            string? recommendationBucket = null)
        {
            if (article == null || !IsEnabled) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(2);
            lock (_stateLock)
            {
                EndCurrentArticleVisitInternal(ref shouldFlush, recorded);

                bool isRevisit = _visitedArticleIds.Contains(article.Id);
                bool hasOpenDetached = _detachedAskMore.TryGetValue(article.Id, out var existingDetached);
                if (hasOpenDetached && existingDetached != null)
                {
                    // Flush any accumulated detached AskMore work before resuming active visit tracking.
                    EmitDetachedAskMoreIfMeaningful(existingDetached, ref shouldFlush, recorded);
                    _detachedAskMore.Remove(article.Id);
                }

                _activeVisit = new ActiveVisitState
                {
                    ArticleId = article.Id,
                    Headline = article.Title ?? string.Empty,
                    ArticleUrl = article.Url ?? string.Empty,
                    FeedId = article.FeedId ?? string.Empty,
                    FeedName = article.FeedName ?? string.Empty,
                    FeedCategory = feedCategory ?? string.Empty,
                    Author = article.Author ?? string.Empty,
                    PublishedUtc = article.PublishedUtc,
                    ArticleAgeHours = Math.Round(Math.Max(0.0, (DateTime.UtcNow - article.PublishedUtc).TotalHours), 2),
                    ListPosition = listPosition >= 0 ? listPosition : null,
                    DisplayedListSize = displayedListSize >= 0 ? displayedListSize : null,
                    WasUnreadOnOpen = wasUnreadOnOpen,
                    IsRevisit = isRevisit,
                    FilterContext = filterContext,
                    RecommendationBucket = recommendationBucket,
                    StartedAtUtc = DateTime.UtcNow,
                    WallStopwatch = Stopwatch.StartNew(),
                    IsLoadingContent = isLoadingContent,
                    BodyWordCount = TelemetryScoringEngine.CountWords(article.ContentClean),
                    SummaryWordCount = TelemetryScoringEngine.CountWords(article.Summary),
                    WasSummaryVisible = wasSummaryVisible,
                    IsAskMoreOpen = hasOpenDetached
                };
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush)
            {
                _ = FlushAsync();
            }
        }

        public void UpdateActiveArticleContentLoaded(string articleId, string? contentClean)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit == null || !string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _activeVisit.IsLoadingContent = false;
                _activeVisit.BodyWordCount = TelemetryScoringEngine.CountWords(contentClean);
            }
        }

        public void UpdateActiveArticleSummaryState(string articleId, string? summary, bool wasSummaryVisible)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit == null || !string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                _activeVisit.WasSummaryVisible = wasSummaryVisible;
                _activeVisit.SummaryWordCount = TelemetryScoringEngine.CountWords(summary);
            }
        }

        public void RecordActiveScrollSample(string articleId, bool isScrollable, double scrollDepth)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit == null || !string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Ignore placeholder spinner state ("Fetching full story...")
                if (_activeVisit.IsLoadingContent) return;

                double clamped = Math.Clamp(scrollDepth, 0.0, 1.0);
                _activeVisit.Scroll.IsBodyScrollable |= isScrollable;
                _activeVisit.Scroll.ScrollEventCount++;
                if (clamped > _activeVisit.Scroll.MaxScrollDepth)
                {
                    _activeVisit.Scroll.MaxScrollDepth = clamped;
                }
            }
        }

        public void RecordSummaryInteraction(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Scroll.SummaryInteracted = true;
                }
            }
        }

        public void TickActiveDwell(double deltaMs, bool readerFocused, string? focusedAskMoreArticleId)
        {
            if (!IsEnabled || deltaMs <= 0) return;
            double clampedDelta = Math.Clamp(deltaMs, 0.0, 1500.0);

            lock (_stateLock)
            {
                bool askMoreFocusedForActive = !string.IsNullOrEmpty(focusedAskMoreArticleId) &&
                                               _activeVisit != null &&
                                               string.Equals(_activeVisit.ArticleId, focusedAskMoreArticleId, StringComparison.OrdinalIgnoreCase);

                if (_activeVisit != null && (readerFocused || askMoreFocusedForActive))
                {
                    _activeVisit.ActiveDwellMs += clampedDelta;
                    if (_activeVisit.IsLoadingContent)
                    {
                        _activeVisit.LoadingWaitMs += clampedDelta;
                    }
                    if (askMoreFocusedForActive)
                    {
                        _activeVisit.AskMoreDwellMs += clampedDelta;
                    }
                }
                else if (!string.IsNullOrEmpty(focusedAskMoreArticleId) &&
                         _detachedAskMore.TryGetValue(focusedAskMoreArticleId, out var detached))
                {
                    detached.AskMoreDwellMs += clampedDelta;
                }
            }
        }

        public void EndCurrentArticleVisit()
        {
            if (_disposed) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                EndCurrentArticleVisitInternal(ref shouldFlush, recorded);
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush)
            {
                _ = FlushAsync();
            }
        }

        public void RecordBookmarkToggled(NewsArticle article, bool isBookmarked, string feedCategory, bool fromSavedView = false)
        {
            if (article == null || !IsEnabled) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                if (!fromSavedView && _activeVisit != null && string.Equals(_activeVisit.ArticleId, article.Id, StringComparison.OrdinalIgnoreCase))
                {
                    if (isBookmarked)
                    {
                        _activeVisit.Actions.Bookmarked = true;
                    }
                    else
                    {
                        _activeVisit.Actions.Unbookmarked = true;
                    }
                    return;
                }

                if (!isBookmarked)
                {
                    string action = fromSavedView ? TelemetryExplicitActions.SavedUnbookmark : TelemetryExplicitActions.SavedUnbookmark;
                    var (outcome, score) = TelemetryScoringEngine.EvaluateExplicitAction(action);
                    var ev = CreateBaseArticleEvent(article, feedCategory, TelemetryEventTypes.ExplicitFeedback);
                    ev.ExplicitAction = action;
                    ev.SignalOutcome = outcome;
                    ev.EngagementScore = score;
                    ev.Actions = new TelemetryActionSignals { Unbookmarked = true };
                    EnqueueEventLocked(ev, ref shouldFlush, recorded);
                }
                else
                {
                    var ev = CreateBaseArticleEvent(article, feedCategory, TelemetryEventTypes.ExplicitFeedback);
                    ev.ExplicitAction = "bookmark_added";
                    ev.SignalOutcome = TelemetrySignalOutcomes.Positive;
                    ev.EngagementScore = 0.40;
                    ev.Actions = new TelemetryActionSignals { Bookmarked = true };
                    EnqueueEventLocked(ev, ref shouldFlush, recorded);
                }
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
        }

        public void RecordOpenInBrowser(NewsArticle article, string feedCategory, bool fromSavedView = false)
        {
            if (article == null || !IsEnabled) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                if (!fromSavedView && _activeVisit != null && string.Equals(_activeVisit.ArticleId, article.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Actions.OpenedInBrowser = true;
                    return;
                }

                string action = fromSavedView ? TelemetryExplicitActions.SavedOpenBrowser : "open_in_browser";
                var (outcome, score) = fromSavedView
                    ? TelemetryScoringEngine.EvaluateExplicitAction(action)
                    : (TelemetrySignalOutcomes.Positive, 0.35);

                var ev = CreateBaseArticleEvent(article, feedCategory, TelemetryEventTypes.ExplicitFeedback);
                ev.ExplicitAction = action;
                ev.SignalOutcome = outcome;
                ev.EngagementScore = score;
                ev.Actions = new TelemetryActionSignals { OpenedInBrowser = true };
                EnqueueEventLocked(ev, ref shouldFlush, recorded);
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
        }

        public void RecordArticleBodyLinkClicked(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;
            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Actions.ExternalLinkClicks++;
                }
            }
        }

        public void RecordSummaryCopied(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;
            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Actions.SummaryCopied = true;
                }
            }
        }

        public void RecordManualSummaryRequested(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;
            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Actions.ManualSummaryRequested = true;
                }
            }
        }

        public void RecordReadStateToggled(string articleId, bool isNowRead)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;
            lock (_stateLock)
            {
                if (!isNowRead && _activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.Actions.MarkedUnreadManually = true;
                }
            }
        }

        public void RecordAskMoreOpened(NewsArticle article, string feedCategory)
        {
            if (article == null || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, article.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.IsAskMoreOpen = true;
                    _activeVisit.AskMore.Opened = true;
                    return;
                }

                if (!_detachedAskMore.TryGetValue(article.Id, out var detached))
                {
                    detached = CreateDetachedState(article, feedCategory);
                    _detachedAskMore[article.Id] = detached;
                }
                detached.AskMore.Opened = true;
            }
        }

        public void RecordAskMoreQuestionSubmitted(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.AskMore.Opened = true;
                    _activeVisit.AskMore.QuestionCount++;
                }
                else if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    detached.AskMore.Opened = true;
                    detached.AskMore.QuestionCount++;
                }
            }
        }

        public void RecordAskMoreChatModeEntered(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.AskMore.ChatModeEntered = true;
                }
                else if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    detached.AskMore.ChatModeEntered = true;
                }
            }
        }

        public void RecordAskMoreRetry(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.AskMore.RetryCount++;
                }
                else if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    detached.AskMore.RetryCount++;
                }
            }
        }

        public void RecordAskMoreAnswerCopied(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.AskMore.AnswerCopied = true;
                }
                else if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    detached.AskMore.AnswerCopied = true;
                }
            }
        }

        public void RecordAskMoreLinkClicked(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.AskMore.LinkClickedCount++;
                }
                else if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    detached.AskMore.LinkClickedCount++;
                }
            }
        }

        public void RecordAskMoreClosed(string articleId)
        {
            if (string.IsNullOrEmpty(articleId) || !IsEnabled) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                if (_activeVisit != null && string.Equals(_activeVisit.ArticleId, articleId, StringComparison.OrdinalIgnoreCase))
                {
                    _activeVisit.IsAskMoreOpen = false;
                }

                if (_detachedAskMore.TryGetValue(articleId, out var detached))
                {
                    EmitDetachedAskMoreIfMeaningful(detached, ref shouldFlush, recorded);
                    _detachedAskMore.Remove(articleId);
                }
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
        }

        public void RecordImpressionSkip(
            NewsArticle article,
            int listPosition,
            int displayedListSize,
            TelemetryFilterContext filterContext,
            string feedCategory,
            long visibleExposureMs,
            string skipReason,
            int sessionClickCountAtSkip,
            string? recommendationBucket = null)
        {
            if (article == null || !IsEnabled) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                if (_visitedArticleIds.Contains(article.Id) || !_emittedSkipArticleIds.Add(article.Id))
                {
                    return;
                }

                var ev = CreateBaseArticleEvent(article, feedCategory, TelemetryEventTypes.ImpressionSkip);
                ev.ListPosition = listPosition >= 0 ? listPosition : null;
                ev.DisplayedListSize = displayedListSize >= 0 ? displayedListSize : null;
                ev.WasUnreadOnOpen = !article.IsRead;
                ev.FilterContext = filterContext;
                ev.RecommendationBucket = recommendationBucket;
                ev.Skip = new TelemetrySkipMetrics
                {
                    VisibleExposureMs = visibleExposureMs,
                    SkipReason = skipReason,
                    SessionClickCountAtSkip = sessionClickCountAtSkip
                };
                ev.SignalOutcome = TelemetrySignalOutcomes.NegativeSkip;
                ev.EngagementScore = TelemetryScoringEngine.ScoreImpressionSkip(skipReason);

                EnqueueEventLocked(ev, ref shouldFlush, recorded);
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
        }

        public void RecordFeedAction(NewsFeed feed, string explicitAction)
        {
            if (feed == null || string.IsNullOrWhiteSpace(explicitAction) || !IsEnabled) return;

            var (outcome, score) = TelemetryScoringEngine.EvaluateExplicitAction(explicitAction);
            var ev = new TelemetryEvent
            {
                SessionId = _sessionId,
                EventType = TelemetryEventTypes.ExplicitFeedback,
                OccurredAtUtc = DateTime.UtcNow,
                FeedId = feed.Id ?? string.Empty,
                FeedName = feed.Name ?? string.Empty,
                FeedCategory = feed.Category.ToString(),
                ArticleUrl = feed.Url ?? string.Empty,
                ExplicitAction = explicitAction,
                SignalOutcome = outcome,
                EngagementScore = score
            };

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                EnqueueEventLocked(ev, ref shouldFlush, recorded);
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
        }

        public bool RecordAgentFeedback(
            NewsArticle article,
            string feedCategory,
            string signal,
            string? recommendationBucket = null)
        {
            if (article == null || !IsEnabled) return false;
            string? normalized = TelemetryAgentSignals.Normalize(signal);
            if (normalized == null) return false;

            var (outcome, score) = normalized switch
            {
                TelemetryAgentSignals.Followup => (TelemetrySignalOutcomes.StrongPositive, 0.90),
                TelemetryAgentSignals.SummaryRead => (TelemetrySignalOutcomes.Positive, 0.65),
                TelemetryAgentSignals.Opened => (TelemetrySignalOutcomes.Positive, 0.45),
                TelemetryAgentSignals.Skipped => (TelemetrySignalOutcomes.NegativeSkip, -0.25),
                TelemetryAgentSignals.Dismissed => (TelemetrySignalOutcomes.NegativeExplicit, -0.75),
                _ => (TelemetrySignalOutcomes.NeutralSkim, 0.0)
            };

            var ev = CreateBaseArticleEvent(article, feedCategory, TelemetryEventTypes.AgentFeedback);
            ev.ExplicitAction = $"agent:{normalized}";
            ev.RecommendationBucket = recommendationBucket;
            ev.SignalOutcome = outcome;
            ev.EngagementScore = score;
            ev.WasUnreadOnOpen = !article.IsRead;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(1);
            lock (_stateLock)
            {
                EnqueueEventLocked(ev, ref shouldFlush, recorded);
            }

            NotifyRecordedEvents(recorded);
            if (shouldFlush) _ = FlushAsync();
            return true;
        }

        public async Task<int> FlushAsync(CancellationToken ct = default)
        {
            if (_disposed || !IsEnabled) return 0;
            if (Interlocked.CompareExchange(ref _isFlushing, 1, 0) != 0) return 0;

            List<TelemetryEvent> batch;
            lock (_bufferLock)
            {
                if (_pendingEvents.Count == 0)
                {
                    Interlocked.Exchange(ref _isFlushing, 0);
                    return 0;
                }
                batch = new List<TelemetryEvent>(_pendingEvents);
                _pendingEvents.Clear();
            }

            try
            {
                int written = await _storage.AppendBatchAsync(batch, _configService.Settings.AppVersion, ct).ConfigureAwait(false);
                if (written > 0)
                {
                    _logger?.Report($"[Telemetry] Encrypted and persisted {written} interaction record(s).");
                }
                return written;
            }
            catch (Exception ex)
            {
                _logger?.Report($"[Telemetry] Flush failed (re-queueing {batch.Count} records): {ex.Message}");
                RequeueFailedBatch(batch);
                return 0;
            }
            finally
            {
                Interlocked.Exchange(ref _isFlushing, 0);
            }
        }

        public int FlushSync()
        {
            if (_disposed || !_configService.Settings.EnableLocalTelemetry || !_crypto.IsAvailable) return 0;

            List<TelemetryEvent> batch;
            lock (_bufferLock)
            {
                if (_pendingEvents.Count == 0) return 0;
                batch = new List<TelemetryEvent>(_pendingEvents);
                _pendingEvents.Clear();
            }

            try
            {
                int written = _storage.AppendBatchSync(batch, _configService.Settings.AppVersion);
                return written;
            }
            catch (Exception ex)
            {
                _logger?.Report($"[Telemetry] Sync flush failed: {ex.Message}");
                RequeueFailedBatch(batch);
                return 0;
            }
        }

        public void FlushAndShutdown()
        {
            if (_disposed) return;

            bool shouldFlush = false;
            var recorded = new List<TelemetryEvent>(2);
            lock (_stateLock)
            {
                EndCurrentArticleVisitInternal(ref shouldFlush, recorded);
                if (_detachedAskMore.Count > 0)
                {
                    foreach (var kv in _detachedAskMore)
                    {
                        EmitDetachedAskMoreIfMeaningful(kv.Value, ref shouldFlush, recorded);
                    }
                    _detachedAskMore.Clear();
                }
            }

            NotifyRecordedEvents(recorded);
            FlushSync();
        }

        public TelemetryStorageStats GetStorageStats()
        {
            return _storage.GetStats();
        }

        public IReadOnlyList<TelemetryEvent> ReadAllEvents(DateTime? sinceUtc = null, DateTime? untilUtc = null)
        {
            return _storage.ReadAllEvents(sinceUtc, untilUtc);
        }

        public IReadOnlyList<TelemetryEvent> GetEventsSnapshot(int maxDays = 90)
        {
            if (_disposed) return Array.Empty<TelemetryEvent>();

            DateTime? sinceUtc = maxDays > 0 ? DateTime.UtcNow.AddDays(-maxDays) : null;
            var diskEvents = _storage.ReadAllEvents(sinceUtc, null);

            List<TelemetryEvent> pendingSnapshot;
            lock (_bufferLock)
            {
                pendingSnapshot = new List<TelemetryEvent>(_pendingEvents);
            }

            var merged = new List<TelemetryEvent>(diskEvents.Count + pendingSnapshot.Count);
            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var ev in diskEvents)
            {
                if (ev != null && seenIds.Add(ev.EventId))
                {
                    merged.Add(ev);
                }
            }

            foreach (var ev in pendingSnapshot)
            {
                if (ev != null && (!sinceUtc.HasValue || ev.OccurredAtUtc >= sinceUtc.Value) && seenIds.Add(ev.EventId))
                {
                    merged.Add(ev);
                }
            }

            merged.Sort((a, b) => a.OccurredAtUtc.CompareTo(b.OccurredAtUtc));
            return merged;
        }

        public void ClearAllTelemetryData()
        {
            lock (_stateLock)
            {
                _activeVisit = null;
                _detachedAskMore.Clear();
                _visitedArticleIds.Clear();
                _emittedSkipArticleIds.Clear();
            }
            lock (_bufferLock)
            {
                _pendingEvents.Clear();
            }
            _storage.ClearAllData();
            _logger?.Report("[Telemetry] Cleared all encrypted telemetry records.");
            try { TelemetryCleared?.Invoke(); } catch { }
        }

        private void OnPeriodicFlushTick(object? state)
        {
            if (_disposed) return;

            try
            {
                if (IsEnabled)
                {
                    int pendingCount;
                    lock (_bufferLock)
                    {
                        pendingCount = _pendingEvents.Count;
                    }
                    if (pendingCount > 0)
                    {
                        _ = FlushAsync();
                    }
                }
            }
            finally
            {
                if (!_disposed)
                {
                    try { _flushTimer?.Change(PeriodicFlushIntervalMs, Timeout.Infinite); } catch { }
                }
            }
        }

        private void EndCurrentArticleVisitInternal(ref bool shouldFlush, List<TelemetryEvent>? recordedEvents = null)
        {
            if (_activeVisit == null) return;

            var visit = _activeVisit;
            _activeVisit = null;
            visit.WallStopwatch.Stop();

            long activeMs = (long)Math.Round(visit.ActiveDwellMs);
            long wallMs = visit.WallStopwatch.ElapsedMilliseconds;
            visit.AskMore.AskMoreDwellMs = (long)Math.Round(visit.AskMoreDwellMs);

            if (TelemetryScoringEngine.ShouldDiscardAsNoise(activeMs, visit.Actions, visit.AskMore))
            {
                if (visit.IsAskMoreOpen)
                {
                    TrackRemainingDetachedAskMore(visit);
                }
                return;
            }

            _visitedArticleIds.Add(visit.ArticleId);

            var ev = new TelemetryEvent
            {
                SessionId = _sessionId,
                EventType = TelemetryEventTypes.ArticleInteraction,
                OccurredAtUtc = visit.StartedAtUtc,
                EndedAtUtc = DateTime.UtcNow,
                ArticleId = visit.ArticleId,
                Headline = visit.Headline,
                ArticleUrl = visit.ArticleUrl,
                FeedId = visit.FeedId,
                FeedName = visit.FeedName,
                FeedCategory = visit.FeedCategory,
                Author = visit.Author,
                PublishedUtc = visit.PublishedUtc,
                ArticleAgeHours = visit.ArticleAgeHours,
                ListPosition = visit.ListPosition,
                DisplayedListSize = visit.DisplayedListSize,
                WasUnreadOnOpen = visit.WasUnreadOnOpen,
                IsRevisit = visit.IsRevisit,
                FilterContext = visit.FilterContext,
                RecommendationBucket = visit.RecommendationBucket,
                Dwell = new TelemetryDwellMetrics
                {
                    ActiveDwellMs = activeMs,
                    WallDwellMs = wallMs,
                    LoadingWaitMs = (long)Math.Round(visit.LoadingWaitMs),
                    LeftWhileLoading = visit.IsLoadingContent,
                    BodyWordCount = visit.BodyWordCount,
                    SummaryWordCount = visit.SummaryWordCount,
                    WasSummaryVisible = visit.WasSummaryVisible
                },
                Scroll = visit.Scroll,
                AskMore = visit.AskMore,
                Actions = visit.Actions
            };

            TelemetryScoringEngine.EvaluateArticleInteraction(ev);
            EnqueueEventLocked(ev, ref shouldFlush, recordedEvents);

            if (visit.IsAskMoreOpen)
            {
                TrackRemainingDetachedAskMore(visit);
            }
        }

        private void TrackRemainingDetachedAskMore(ActiveVisitState visit)
        {
            _detachedAskMore[visit.ArticleId] = new DetachedAskMoreState
            {
                ArticleId = visit.ArticleId,
                Headline = visit.Headline,
                ArticleUrl = visit.ArticleUrl,
                FeedId = visit.FeedId,
                FeedName = visit.FeedName,
                FeedCategory = visit.FeedCategory,
                Author = visit.Author,
                PublishedUtc = visit.PublishedUtc,
                ArticleAgeHours = visit.ArticleAgeHours,
                StartedAtUtc = DateTime.UtcNow,
                AskMore = { Opened = true }
            };
        }

        private void EmitDetachedAskMoreIfMeaningful(DetachedAskMoreState detached, ref bool shouldFlush, List<TelemetryEvent>? recordedEvents = null)
        {
            long dwellMs = (long)Math.Round(detached.AskMoreDwellMs);
            detached.AskMore.AskMoreDwellMs = dwellMs;

            bool hasActivity = detached.AskMore.QuestionCount > 0 ||
                               detached.AskMore.AnswerCopied ||
                               detached.AskMore.LinkClickedCount > 0 ||
                               dwellMs >= TelemetryScoringEngine.MinMeaningfulDwellMs;
            if (!hasActivity) return;

            var (outcome, score) = TelemetryScoringEngine.EvaluateDetachedAskMore(detached.AskMore, dwellMs);
            var ev = new TelemetryEvent
            {
                SessionId = _sessionId,
                EventType = TelemetryEventTypes.AskMoreFollowup,
                OccurredAtUtc = detached.StartedAtUtc,
                EndedAtUtc = DateTime.UtcNow,
                ArticleId = detached.ArticleId,
                Headline = detached.Headline,
                ArticleUrl = detached.ArticleUrl,
                FeedId = detached.FeedId,
                FeedName = detached.FeedName,
                FeedCategory = detached.FeedCategory,
                Author = detached.Author,
                PublishedUtc = detached.PublishedUtc,
                ArticleAgeHours = detached.ArticleAgeHours,
                AskMore = detached.AskMore,
                SignalOutcome = outcome,
                EngagementScore = score
            };
            EnqueueEventLocked(ev, ref shouldFlush, recordedEvents);
        }

        private TelemetryEvent CreateBaseArticleEvent(NewsArticle article, string feedCategory, string eventType)
        {
            return new TelemetryEvent
            {
                SessionId = _sessionId,
                EventType = eventType,
                OccurredAtUtc = DateTime.UtcNow,
                ArticleId = article.Id ?? string.Empty,
                Headline = article.Title ?? string.Empty,
                ArticleUrl = article.Url ?? string.Empty,
                FeedId = article.FeedId ?? string.Empty,
                FeedName = article.FeedName ?? string.Empty,
                FeedCategory = feedCategory ?? string.Empty,
                Author = article.Author ?? string.Empty,
                PublishedUtc = article.PublishedUtc,
                ArticleAgeHours = Math.Round(Math.Max(0.0, (DateTime.UtcNow - article.PublishedUtc).TotalHours), 2)
            };
        }

        private static DetachedAskMoreState CreateDetachedState(NewsArticle article, string feedCategory)
        {
            return new DetachedAskMoreState
            {
                ArticleId = article.Id ?? string.Empty,
                Headline = article.Title ?? string.Empty,
                ArticleUrl = article.Url ?? string.Empty,
                FeedId = article.FeedId ?? string.Empty,
                FeedName = article.FeedName ?? string.Empty,
                FeedCategory = feedCategory ?? string.Empty,
                Author = article.Author ?? string.Empty,
                PublishedUtc = article.PublishedUtc,
                ArticleAgeHours = Math.Round(Math.Max(0.0, (DateTime.UtcNow - article.PublishedUtc).TotalHours), 2),
                StartedAtUtc = DateTime.UtcNow
            };
        }

        private void EnqueueEventLocked(TelemetryEvent ev, ref bool shouldFlush, List<TelemetryEvent>? recordedEvents = null)
        {
            lock (_bufferLock)
            {
                if (_pendingEvents.Count >= MaxBufferCapacity)
                {
                    _pendingEvents.RemoveAt(0);
                }
                _pendingEvents.Add(ev);
                if (_pendingEvents.Count >= FlushBatchThreshold)
                {
                    shouldFlush = true;
                }
            }
            recordedEvents?.Add(ev);
        }

        private void NotifyRecordedEvents(List<TelemetryEvent> recordedEvents)
        {
            if (recordedEvents == null || recordedEvents.Count == 0) return;
            var handler = EventRecorded;
            if (handler == null) return;

            foreach (var ev in recordedEvents)
            {
                try { handler(ev); } catch { }
            }
        }

        private void RequeueFailedBatch(List<TelemetryEvent> batch)
        {
            lock (_bufferLock)
            {
                int total = batch.Count + _pendingEvents.Count;
                if (total > MaxBufferCapacity)
                {
                    int toDrop = total - MaxBufferCapacity;
                    if (toDrop >= batch.Count)
                    {
                        batch.Clear();
                    }
                    else
                    {
                        batch.RemoveRange(0, toDrop);
                    }
                }
                if (batch.Count > 0)
                {
                    _pendingEvents.InsertRange(0, batch);
                }
            }
        }

        public void Dispose()
        {
            if (_disposed) return;

            try { FlushAndShutdown(); } catch { }

            _disposed = true;
            _configService.SettingsChanged -= OnSettingsChanged;

            try { _flushTimer?.Dispose(); } catch { }
            _flushTimer = null;

            _storage.Dispose();
            _crypto.Dispose();
        }

        private sealed class ActiveVisitState
        {
            public string ArticleId { get; init; } = string.Empty;
            public string Headline { get; init; } = string.Empty;
            public string ArticleUrl { get; init; } = string.Empty;
            public string FeedId { get; init; } = string.Empty;
            public string FeedName { get; init; } = string.Empty;
            public string FeedCategory { get; init; } = string.Empty;
            public string Author { get; init; } = string.Empty;
            public DateTime PublishedUtc { get; init; }
            public double ArticleAgeHours { get; init; }
            public int? ListPosition { get; init; }
            public int? DisplayedListSize { get; init; }
            public bool WasUnreadOnOpen { get; init; }
            public bool IsRevisit { get; init; }
            public TelemetryFilterContext? FilterContext { get; init; }
            public string? RecommendationBucket { get; init; }
            public DateTime StartedAtUtc { get; init; }
            public Stopwatch WallStopwatch { get; init; } = null!;

            public bool IsLoadingContent { get; set; }
            public int BodyWordCount { get; set; }
            public int SummaryWordCount { get; set; }
            public bool WasSummaryVisible { get; set; }

            public double ActiveDwellMs { get; set; }
            public double LoadingWaitMs { get; set; }
            public double AskMoreDwellMs { get; set; }
            public bool IsAskMoreOpen { get; set; }

            public TelemetryScrollMetrics Scroll { get; } = new TelemetryScrollMetrics();
            public TelemetryAskMoreMetrics AskMore { get; } = new TelemetryAskMoreMetrics();
            public TelemetryActionSignals Actions { get; } = new TelemetryActionSignals();
        }

        private sealed class DetachedAskMoreState
        {
            public string ArticleId { get; init; } = string.Empty;
            public string Headline { get; init; } = string.Empty;
            public string ArticleUrl { get; init; } = string.Empty;
            public string FeedId { get; init; } = string.Empty;
            public string FeedName { get; init; } = string.Empty;
            public string FeedCategory { get; init; } = string.Empty;
            public string Author { get; init; } = string.Empty;
            public DateTime PublishedUtc { get; init; }
            public double ArticleAgeHours { get; init; }
            public DateTime StartedAtUtc { get; init; }
            public double AskMoreDwellMs { get; set; }
            public TelemetryAskMoreMetrics AskMore { get; } = new TelemetryAskMoreMetrics();
        }
    }
}
