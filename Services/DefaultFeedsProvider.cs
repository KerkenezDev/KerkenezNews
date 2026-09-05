using System.Collections.Generic;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public static class DefaultFeedsProvider
    {
        public static List<NewsFeed> GetCuratedDefaults()
        {
            return new List<NewsFeed>
            {
                new NewsFeed
                {
                    Name = "Ars Technica",
                    Url = "https://feeds.arstechnica.com/arstechnica/index",
                    WebUrl = "https://arstechnica.com",
                    Category = FeedCategory.Technology,
                    IsEnabled = true
                },
                new NewsFeed
                {
                    Name = "Hacker News",
                    Url = "https://news.ycombinator.com/rss",
                    WebUrl = "https://news.ycombinator.com",
                    Category = FeedCategory.Technology,
                    IsEnabled = true
                },
                new NewsFeed
                {
                    Name = "The Verge",
                    Url = "https://www.theverge.com/rss/index.xml",
                    WebUrl = "https://www.theverge.com",
                    Category = FeedCategory.Technology,
                    IsEnabled = true
                },
                new NewsFeed
                {
                    Name = "BBC World News",
                    Url = "http://feeds.bbci.co.uk/news/world/rss.xml",
                    WebUrl = "https://www.bbc.com/news/world",
                    Category = FeedCategory.World,
                    IsEnabled = true
                },
                new NewsFeed
                {
                    Name = "TechCrunch",
                    Url = "https://techcrunch.com/feed/",
                    WebUrl = "https://techcrunch.com",
                    Category = FeedCategory.Business,
                    IsEnabled = true
                },
                new NewsFeed
                {
                    Name = "NASA Science",
                    Url = "https://www.nasa.gov/rss/dyn/breaking_news.rss",
                    WebUrl = "https://www.nasa.gov",
                    Category = FeedCategory.Science,
                    IsEnabled = true
                }
            };
        }
    }
}
