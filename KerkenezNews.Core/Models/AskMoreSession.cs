using System.Collections.Generic;

namespace KerkenezNews.Models
{
    /// <summary>
    /// Represents a single user question and assistant answer turn within an in-memory Ask More session.
    /// </summary>
    public sealed class AskMoreTurn
    {
        public string Question { get; set; } = string.Empty;
        public string Answer { get; set; } = string.Empty;
        public bool WasStopped { get; set; }
        public bool IsError { get; set; }
    }

    /// <summary>
    /// Ephemeral in-memory Ask More state for a specific news article (never persisted to disk).
    /// </summary>
    public sealed class AskMoreSession
    {
        public string ArticleKey { get; init; } = string.Empty;
        public string FeedId { get; init; } = string.Empty;
        public bool IsChatMode { get; set; }
        public string DraftInput { get; set; } = string.Empty;
        public List<AskMoreTurn> Turns { get; } = new List<AskMoreTurn>();

        public static string BuildKey(NewsArticle article)
        {
            if (!string.IsNullOrWhiteSpace(article.Id))
            {
                return article.Id;
            }
            if (!string.IsNullOrWhiteSpace(article.Url))
            {
                return article.Url;
            }
            return article.Title ?? string.Empty;
        }
    }
}
