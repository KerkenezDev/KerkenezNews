using System;
using System.Text.Json.Serialization;

namespace KerkenezNews.Models
{
    public class NewsFeed
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; } = "News Feed";
        public string Url { get; set; } = "";
        public string WebUrl { get; set; } = "";
        public FeedCategory Category { get; set; } = FeedCategory.General;
        public string IconUrl { get; set; } = "";
        public bool IsEnabled { get; set; } = true;

        public DateTime? LastUpdatedUtc { get; set; }
        public string? LastEtag { get; set; }
        public string? LastModifiedHeader { get; set; }

        [JsonIgnore]
        public int UnreadCount { get; set; } = 0;

        [JsonIgnore]
        public int TotalArticlesCount { get; set; } = 0;

        [JsonIgnore]
        public string SyncStatus { get; set; } = "OK";

        public override string ToString() => $"{Name} ({Category})";
    }
}
