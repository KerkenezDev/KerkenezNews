using System;

namespace KerkenezNews.Models
{
    public enum HeadlineSortMode
    {
        Recommended = 0,
        DateDesc = 1,
        DateAsc = 2,
        TitleAsc = 3,
        TitleDesc = 4,
        SourceAsc = 5,
        SourceDesc = 6
    }

    public static class HeadlineSortModeHelper
    {
        public static HeadlineSortMode ParseOrDefault(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return HeadlineSortMode.Recommended;
            }

            if (Enum.TryParse<HeadlineSortMode>(value.Trim(), ignoreCase: true, out var parsed) &&
                Enum.IsDefined(parsed))
            {
                return parsed;
            }

            return HeadlineSortMode.Recommended;
        }
    }
}
