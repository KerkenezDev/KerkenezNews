using System;

namespace KerkenezNews.Models
{
    public static class SummaryStatuses
    {
        public const string None = "none";
        public const string Queued = "queued";
        public const string Running = "running";
        public const string Ready = "ready";
        public const string Failed = "failed";
    }

    public class NewsArticle
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string FeedId { get; set; } = "";
        public string FeedName { get; set; } = "";
        public string Title { get; set; } = "";
        public string Url { get; set; } = "";
        public string Author { get; set; } = "";
        public DateTime PublishedUtc { get; set; } = DateTime.UtcNow;

        /// <summary>
        /// Raw HTML or description from RSS/Atom item.
        /// </summary>
        public string ContentHtml { get; set; } = "";

        /// <summary>
        /// Clean text body stripped of HTML tags for clean reading and compact AI token usage.
        /// </summary>
        public string ContentClean { get; set; } = "";

        /// <summary>
        /// AI generated executive summary (Key Takeaways, Strategic Impact).
        /// </summary>
        public string Summary { get; set; } = "";

        public string SummaryStatus { get; set; } = SummaryStatuses.None;
        public int SummaryPriority { get; set; } = 0;
        public DateTime? SummaryUpdatedUtc { get; set; }
        public string SummaryError { get; set; } = "";
        public int? SummaryWorkerPid { get; set; }

        /// <summary>
        /// Urgency/Importance ranking from 1 to 3:
        /// 1 = Breaking / High Impact Urgent,
        /// 2 = Normal / Standard News (Default),
        /// 3 = Minor / Fluff / Routine.
        /// </summary>
        public int Priority { get; set; } = 2;

        public bool IsRead { get; set; } = false;
        public bool IsBookmarked { get; set; } = false;
        public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;

        public int EstimatedReadingMinutes
        {
            get
            {
                if (string.IsNullOrWhiteSpace(ContentClean)) return 1;
                string plain = Services.LlmSummarizerService.StripMarkdownToPlainText(ContentClean);
                if (string.IsNullOrWhiteSpace(plain)) return 1;
                int words = plain.Split(new[] { ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries).Length;
                return Math.Max(1, (int)Math.Ceiling(words / 200.0));
            }
        }

        public string GetPriorityBadge() => Priority switch
        {
            1 => "⚡",
            _ => ""
        };
    }

    public class ArticleLink
    {
        public string Text { get; set; } = string.Empty;
        public string Url { get; set; } = string.Empty;
    }
}
