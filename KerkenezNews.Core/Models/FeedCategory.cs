namespace KerkenezNews.Models
{
    public enum FeedCategory
    {
        All = 0,
        General = 1,
        Technology = 2,
        World = 3,
        Business = 4,
        Science = 5,
        Gaming = 6,
        Custom = 7
    }

    public static class FeedCategoryExtensions
    {
        public static string GetDisplayName(this FeedCategory cat) => cat switch
        {
            FeedCategory.All => "All Categories",
            FeedCategory.General => "General News",
            FeedCategory.Technology => "Technology",
            FeedCategory.World => "World News",
            FeedCategory.Business => "Business & Finance",
            FeedCategory.Science => "Science",
            FeedCategory.Gaming => "Gaming",
            _ => "Custom"
        };
    }
}
