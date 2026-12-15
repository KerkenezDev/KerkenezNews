using System;
using System.Collections.Generic;

namespace KerkenezNews.Models
{
    public static class TelemetrySchema
    {
        public const int CurrentSchemaVersion = 1;
    }

    public static class TelemetryEventTypes
    {
        public const string ArticleInteraction = "article_interaction";
        public const string ImpressionSkip = "impression_skip";
        public const string ExplicitFeedback = "explicit_feedback";
        public const string AskMoreFollowup = "ask_more_followup";
        public const string AgentFeedback = "agent_feedback";
    }

    public static class TelemetryAgentSignals
    {
        public const string Opened = "opened";
        public const string SummaryRead = "summary_read";
        public const string Followup = "followup";
        public const string Dismissed = "dismissed";
        public const string Skipped = "skipped";

        public static string? Normalize(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return null;
            return raw.Trim().ToLowerInvariant().Replace("-", "_") switch
            {
                "opened" => Opened,
                "summary_read" => SummaryRead,
                "summaryread" => SummaryRead,
                "followup" => Followup,
                "dismissed" => Dismissed,
                "skipped" => Skipped,
                _ => null
            };
        }
    }

    public static class TelemetrySignalOutcomes
    {
        public const string StrongPositive = "strong_positive";
        public const string Positive = "positive";
        public const string NeutralSkim = "neutral_skim";
        public const string QuickBounce = "quick_bounce";
        public const string LoadingAbandon = "loading_abandon";
        public const string NegativeSkip = "negative_skip";
        public const string NegativeExplicit = "negative_explicit";
    }

    public static class TelemetrySkipReasons
    {
        public const string ScrolledPast = "scrolled_past";
        public const string ClickedSibling = "clicked_sibling";
        public const string BulkMarkedRead = "bulk_marked_read";
    }

    public static class TelemetryExplicitActions
    {
        public const string SavedOpenBrowser = "saved_open_browser";
        public const string SavedUnbookmark = "saved_unbookmark";
        public const string FeedAdded = "feed_added";
        public const string FeedPaused = "feed_paused";
        public const string FeedResumed = "feed_resumed";
        public const string FeedRemoved = "feed_removed";
    }

    public sealed class TelemetryFilterContext
    {
        public string? CategoryFilter { get; set; }
        public string? AiFilter { get; set; }
        public bool HasSearchQuery { get; set; }
        public int SearchQueryLength { get; set; }
        public string SortColumn { get; set; } = "default";
        public string SortOrder { get; set; } = "none";
        public bool OnlyUnread { get; set; }
        public string? AiBackendMode { get; set; }
    }

    public sealed class TelemetryDwellMetrics
    {
        public long ActiveDwellMs { get; set; }
        public long WallDwellMs { get; set; }
        public long LoadingWaitMs { get; set; }
        public bool LeftWhileLoading { get; set; }
        public int BodyWordCount { get; set; }
        public int SummaryWordCount { get; set; }
        public bool WasSummaryVisible { get; set; }
        public double ExpectedReadSeconds { get; set; }
        public double NormalizedDwell { get; set; }
    }

    public sealed class TelemetryScrollMetrics
    {
        public bool IsBodyScrollable { get; set; }
        public double MaxScrollDepth { get; set; }
        public int ScrollEventCount { get; set; }
        public bool ScrollCompletion { get; set; }
        public bool SummaryInteracted { get; set; }
        public double EffectiveScrollWeight { get; set; }
    }

    public sealed class TelemetryAskMoreMetrics
    {
        public bool Opened { get; set; }
        public int QuestionCount { get; set; }
        public bool ChatModeEntered { get; set; }
        public int RetryCount { get; set; }
        public bool AnswerCopied { get; set; }
        public int LinkClickedCount { get; set; }
        public long AskMoreDwellMs { get; set; }
    }

    public sealed class TelemetryActionSignals
    {
        public bool Bookmarked { get; set; }
        public bool Unbookmarked { get; set; }
        public bool OpenedInBrowser { get; set; }
        public int ExternalLinkClicks { get; set; }
        public bool SummaryCopied { get; set; }
        public bool ManualSummaryRequested { get; set; }
        public bool MarkedUnreadManually { get; set; }
    }

    public sealed class TelemetrySkipMetrics
    {
        public long VisibleExposureMs { get; set; }
        public string SkipReason { get; set; } = TelemetrySkipReasons.ScrolledPast;
        public int SessionClickCountAtSkip { get; set; }
    }

    public sealed class TelemetryEvent
    {
        public int SchemaVersion { get; set; } = TelemetrySchema.CurrentSchemaVersion;
        public string EventId { get; set; } = Guid.NewGuid().ToString("N");
        public string SessionId { get; set; } = string.Empty;
        public string EventType { get; set; } = TelemetryEventTypes.ArticleInteraction;
        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
        public DateTime? EndedAtUtc { get; set; }

        // Article & Feed Metadata
        public string ArticleId { get; set; } = string.Empty;
        public string Headline { get; set; } = string.Empty;
        public string ArticleUrl { get; set; } = string.Empty;
        public string FeedId { get; set; } = string.Empty;
        public string FeedName { get; set; } = string.Empty;
        public string FeedCategory { get; set; } = string.Empty;
        public string? AiCategory { get; set; }
        public string Author { get; set; } = string.Empty;
        public DateTime? PublishedUtc { get; set; }
        public double? ArticleAgeHours { get; set; }

        // List & Ranking Context
        public int? ListPosition { get; set; }
        public int? DisplayedListSize { get; set; }
        public bool? WasUnreadOnOpen { get; set; }
        public bool? IsRevisit { get; set; }
        public TelemetryFilterContext? FilterContext { get; set; }

        // Signal Breakdowns
        public TelemetryDwellMetrics? Dwell { get; set; }
        public TelemetryScrollMetrics? Scroll { get; set; }
        public TelemetryAskMoreMetrics? AskMore { get; set; }
        public TelemetryActionSignals? Actions { get; set; }
        public TelemetrySkipMetrics? Skip { get; set; }

        public string? ExplicitAction { get; set; }
        public string? RecommendationBucket { get; set; }
        public string SignalOutcome { get; set; } = TelemetrySignalOutcomes.NeutralSkim;
        public double EngagementScore { get; set; }
    }

    public sealed class TelemetryBatchEnvelopePayload
    {
        public int SchemaVersion { get; set; } = TelemetrySchema.CurrentSchemaVersion;
        public string BatchId { get; set; } = Guid.NewGuid().ToString("N");
        public string AppVersion { get; set; } = "1.0.0";
        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
        public List<TelemetryEvent> Events { get; set; } = new List<TelemetryEvent>();
    }

    public sealed class TelemetryStorageStats
    {
        public int FileCount { get; set; }
        public long TotalBytes { get; set; }
        public int BatchCount { get; set; }
        public int RecordCount { get; set; }
        public bool HasKeyFile { get; set; }
    }
}
