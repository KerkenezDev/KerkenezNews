using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class FeedParserService
    {
        private static readonly HttpClient HttpClient = new HttpClient(new HttpClientHandler
        {
            AutomaticDecompression = DecompressionMethods.All,
            AllowAutoRedirect = true
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        };

        static FeedParserService()
        {
            HttpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36");
            HttpClient.DefaultRequestHeaders.Accept.ParseAdd("text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,*/*;q=0.8");
            HttpClient.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US,en;q=0.9");
        }

        public async Task<(List<NewsArticle> Articles, string? NewEtag, string? NewLastModified)> FetchAndParseFeedAsync(
            NewsFeed feed,
            CancellationToken ct = default)
        {
            var articles = new List<NewsArticle>();
            if (string.IsNullOrWhiteSpace(feed.Url)) return (articles, null, null);

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, feed.Url);

                if (!string.IsNullOrWhiteSpace(feed.LastEtag))
                {
                    request.Headers.TryAddWithoutValidation("If-None-Match", feed.LastEtag);
                }

                if (!string.IsNullOrWhiteSpace(feed.LastModifiedHeader))
                {
                    request.Headers.TryAddWithoutValidation("If-Modified-Since", feed.LastModifiedHeader);
                }

                using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

                if (response.StatusCode == HttpStatusCode.NotModified)
                {
                    // 304 Not Modified: no new articles
                    return (articles, feed.LastEtag, feed.LastModifiedHeader);
                }

                response.EnsureSuccessStatusCode();

                string? etag = response.Headers.ETag?.Tag;
                string? lastModified = response.Content.Headers.LastModified?.ToString("R");

                string content = await response.Content.ReadAsStringAsync(ct);
                content = content.Trim();

                if (content.StartsWith("{") || content.StartsWith("["))
                {
                    // JSON Feed
                    articles = ParseJsonFeed(content, feed.Id, feed.Name);
                }
                else
                {
                    // XML Feed (RSS or Atom)
                    articles = ParseXmlFeed(content, feed.Id, feed.Name);
                }

                return (articles, etag, lastModified);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedParser] Error fetching feed {feed.Name}: {ex.Message}");
                throw;
            }
        }

        public async Task<string> FetchFullArticleTextAsync(string url, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                return string.Empty;

            // 1. Check for YouTube video / shorts links
            if (url.Contains("youtube.com/watch", StringComparison.OrdinalIgnoreCase) ||
                url.Contains("youtube.com/shorts", StringComparison.OrdinalIgnoreCase) ||
                url.Contains("youtu.be/", StringComparison.OrdinalIgnoreCase))
            {
                return await FetchYouTubeDetailsAsync(url, ct);
            }

            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.TryAddWithoutValidation("Accept", "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8");

                using var response = await HttpClient.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
                if (!response.IsSuccessStatusCode) return string.Empty;

                string html = await response.Content.ReadAsStringAsync(ct);
                if (string.IsNullOrWhiteSpace(html)) return string.Empty;

                // Extract OpenGraph / Meta description as high-quality candidate fallback
                string metaDescription = "";
                var ogDescMatch = Regex.Match(html, @"<meta[^>]+property=[""']og:description[""'][^>]+content=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                if (!ogDescMatch.Success)
                {
                    ogDescMatch = Regex.Match(html, @"<meta[^>]+content=[""']([^""']+)[""'][^>]+property=[""']og:description[""']", RegexOptions.IgnoreCase);
                }
                if (!ogDescMatch.Success)
                {
                    ogDescMatch = Regex.Match(html, @"<meta[^>]+name=[""']description[""'][^>]+content=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
                }
                if (!ogDescMatch.Success)
                {
                    ogDescMatch = Regex.Match(html, @"<meta[^>]+content=[""']([^""']+)[""'][^>]+name=[""']description[""']", RegexOptions.IgnoreCase);
                }
                if (ogDescMatch.Success)
                {
                    metaDescription = CleanText(WebUtility.HtmlDecode(ogDescMatch.Groups[1].Value.Trim()));
                }

                // Strip non-content blocks
                html = Regex.Replace(html, @"<script[^>]*>[\s\S]*?</script>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<style[^>]*>[\s\S]*?</style>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<noscript[^>]*>[\s\S]*?</noscript>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<svg[^>]*>[\s\S]*?</svg>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<nav[^>]*>[\s\S]*?</nav>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<header[^>]*>[\s\S]*?</header>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<footer[^>]*>[\s\S]*?</footer>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<aside[^>]*>[\s\S]*?</aside>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<form[^>]*>[\s\S]*?</form>", "", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"<button[^>]*>[\s\S]*?</button>", "", RegexOptions.IgnoreCase);

                // Try finding main article container
                string targetHtml = "";
                var articleMatch = Regex.Match(html, @"<article[^>]*>([\s\S]*?)</article>", RegexOptions.IgnoreCase);
                if (articleMatch.Success && articleMatch.Groups[1].Value.Length > 200)
                {
                    targetHtml = articleMatch.Groups[1].Value;
                }
                else
                {
                    var divMatch = Regex.Match(html, @"<div[^>]+(?:class|id)=[""'][^""']*(?:article[-_]?body|story[-_]?body|post[-_]?content|entry[-_]?content|main[-_]?content|article__content)[^""']*[""'][^>]*>([\s\S]*?)</div>", RegexOptions.IgnoreCase);
                    if (divMatch.Success && divMatch.Groups[1].Value.Length > 200)
                    {
                        targetHtml = divMatch.Groups[1].Value;
                    }
                    else
                    {
                        var mainMatch = Regex.Match(html, @"<main[^>]*>([\s\S]*?)</main>", RegexOptions.IgnoreCase);
                        if (mainMatch.Success && mainMatch.Groups[1].Value.Length > 200)
                        {
                            targetHtml = mainMatch.Groups[1].Value;
                        }
                        else
                        {
                            targetHtml = html;
                        }
                    }
                }

                // Extract substantive paragraphs
                var pMatches = Regex.Matches(targetHtml, @"<p[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase);
                var paragraphs = new List<string>();

                void CollectParagraphs(MatchCollection matches)
                {
                    foreach (Match match in matches)
                    {
                        string pRaw = match.Groups[1].Value;
                        string pClean = Regex.Replace(pRaw, @"<[^>]+>", " ");
                        pClean = CleanText(pClean);
                        pClean = Regex.Replace(pClean, @"\s+", " ").Trim();

                        // Filter boilerplate and short non-article texts
                        if (pClean.Length >= 25 &&
                            !pClean.StartsWith("Cookie", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Sign up", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Follow us", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Image copyright", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Image caption", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Getty Images", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Copyright ", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Share this", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Advertisement", StringComparison.OrdinalIgnoreCase) &&
                            !pClean.StartsWith("Related Topics", StringComparison.OrdinalIgnoreCase))
                        {
                            paragraphs.Add(pClean);
                        }
                    }
                }

                CollectParagraphs(pMatches);

                // If container-targeted extraction yielded very few paragraphs, search whole cleaned HTML
                if (paragraphs.Count < 2 && targetHtml != html)
                {
                    paragraphs.Clear();
                    var allPMatches = Regex.Matches(html, @"<p[^>]*>([\s\S]*?)</p>", RegexOptions.IgnoreCase);
                    CollectParagraphs(allPMatches);
                }

                if (paragraphs.Count >= 2)
                {
                    return string.Join("\r\n\r\n", paragraphs);
                }

                if (paragraphs.Count == 1 && paragraphs[0].Length > 100)
                {
                    return paragraphs[0];
                }

                if (!string.IsNullOrWhiteSpace(metaDescription) && metaDescription.Length > 40)
                {
                    if (paragraphs.Count == 1)
                    {
                        return $"{metaDescription}\r\n\r\n{paragraphs[0]}";
                    }
                    return $"{metaDescription}\r\n\r\n[Note: Limited text preview available. Click '🌐 Open in Browser' to view the full page.]";
                }

                // Fallback: full text strip of targetHtml
                string fallback = StripHtmlToPlainText(targetHtml);
                if (fallback.Length > 100)
                {
                    if (fallback.Length > 3500) fallback = fallback.Substring(0, 3500) + "...";
                    return fallback;
                }

                return string.Empty;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedParser] Error extracting full article from {url}: {ex.Message}");
                return string.Empty;
            }
        }

        private static async Task<string> FetchYouTubeDetailsAsync(string url, CancellationToken ct)
        {
            try
            {
                string oembedUrl = $"https://www.youtube.com/oembed?url={Uri.EscapeDataString(url)}&format=json";
                using var response = await HttpClient.GetAsync(oembedUrl, ct);
                if (response.IsSuccessStatusCode)
                {
                    string json = await response.Content.ReadAsStringAsync(ct);
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;
                    string title = root.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                    string author = root.TryGetProperty("author_name", out var a) ? a.GetString() ?? "" : "";
                    string authorUrl = root.TryGetProperty("author_url", out var au) ? au.GetString() ?? "" : "";

                    var sb = new StringBuilder();
                    sb.AppendLine("🎬 [YouTube Video]");
                    if (!string.IsNullOrWhiteSpace(title))
                        sb.AppendLine($"Title: {title}");
                    if (!string.IsNullOrWhiteSpace(author))
                        sb.AppendLine($"Channel: {author} ({authorUrl})");
                    sb.AppendLine($"Link: {url}");
                    sb.AppendLine();
                    sb.AppendLine("📺 This is a video link shared on the feed. Click the '🌐 Open in Browser' button in the toolbar above to watch it on YouTube.");
                    return sb.ToString();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedParser] YouTube oEmbed error: {ex.Message}");
            }

            return $"🎬 [YouTube Video]\r\nLink: {url}\r\n\r\n📺 Click '🌐 Open in Browser' in the toolbar above to watch this video on YouTube.";
        }

        public static List<NewsArticle> ParseXmlFeed(string xmlContent, string feedId, string feedName)
        {
            var articles = new List<NewsArticle>();

            try
            {
                // Remove XML BOM or trailing junk if present
                int firstXml = xmlContent.IndexOf('<');
                if (firstXml > 0) xmlContent = xmlContent.Substring(firstXml);

                var doc = XDocument.Parse(xmlContent);
                var root = doc.Root;
                if (root == null) return articles;

                // 1. Check for Atom feed (<feed xmlns="http://www.w3.org/2005/Atom">)
                XNamespace atomNs = "http://www.w3.org/2005/Atom";
                var entries = root.Elements(atomNs + "entry").ToList();
                if (entries.Count == 0)
                {
                    entries = root.Elements("entry").ToList();
                }

                if (entries.Count > 0)
                {
                    foreach (var entry in entries)
                    {
                        var article = ParseAtomEntry(entry, feedId, feedName);
                        if (article != null) articles.Add(article);
                    }
                    return articles;
                }

                // 2. Check for RSS 0.9x / 2.0 (<rss><channel><item>)
                var channel = root.Element("channel") ?? root.Descendants("channel").FirstOrDefault();
                var items = (channel != null ? channel.Elements("item") : root.Descendants("item")).ToList();

                foreach (var item in items)
                {
                    var article = ParseRssItem(item, feedId, feedName);
                    if (article != null) articles.Add(article);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[FeedParser] XML parse error: {ex.Message}");
            }

            return articles;
        }

        private static NewsArticle? ParseRssItem(XElement item, string feedId, string feedName)
        {
            string title = CleanText(item.Element("title")?.Value ?? "");
            string link = item.Element("link")?.Value?.Trim() ?? "";

            if (string.IsNullOrWhiteSpace(link))
            {
                var guidEl = item.Element("guid");
                if (guidEl != null && (guidEl.Attribute("isPermaLink")?.Value == "true" || guidEl.Value.StartsWith("http", StringComparison.OrdinalIgnoreCase)))
                {
                    link = guidEl.Value.Trim();
                }
            }

            if (string.IsNullOrWhiteSpace(title) && string.IsNullOrWhiteSpace(link)) return null;

            string author = item.Element("author")?.Value?.Trim() ?? "";
            if (string.IsNullOrWhiteSpace(author))
            {
                XNamespace dc = "http://purl.org/dc/elements/1.1/";
                author = item.Element(dc + "creator")?.Value?.Trim() ?? "";
            }

            DateTime published = DateTime.UtcNow;
            string pubDateStr = item.Element("pubDate")?.Value?.Trim() ?? "";
            if (!string.IsNullOrWhiteSpace(pubDateStr))
            {
                if (DateTime.TryParse(pubDateStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var dt))
                {
                    published = dt;
                }
                else if (DateTime.TryParse(pubDateStr, out dt))
                {
                    published = dt.ToUniversalTime();
                }
            }

            XNamespace contentNs = "http://purl.org/rss/1.0/modules/content/";
            string contentHtml = item.Element(contentNs + "encoded")?.Value ?? item.Element("description")?.Value ?? "";
            string contentClean = StripHtmlToPlainText(contentHtml);

            // Sanitize Hacker News and aggregators that put a link titled "Comments" in the description
            if (contentClean.Trim().Equals("Comments", StringComparison.OrdinalIgnoreCase))
            {
                string commentsUrl = item.Element("comments")?.Value?.Trim() ?? "";
                if (!string.IsNullOrWhiteSpace(commentsUrl))
                {
                    contentClean = $"Hacker News Discussion: {commentsUrl}";
                }
                else
                {
                    contentClean = string.Empty;
                }
            }

            return new NewsArticle
            {
                FeedId = feedId,
                FeedName = feedName,
                Title = title,
                Url = link,
                Author = author,
                PublishedUtc = published,
                ContentHtml = contentHtml,
                ContentClean = contentClean
            };
        }

        private static NewsArticle? ParseAtomEntry(XElement entry, string feedId, string feedName)
        {
            XNamespace ns = entry.Name.Namespace;
            string title = CleanText(entry.Element(ns + "title")?.Value ?? entry.Element("title")?.Value ?? "");

            var links = entry.Elements(ns + "link").Concat(entry.Elements("link")).ToList();
            string link = "";
            var altLink = links.FirstOrDefault(l => l.Attribute("rel")?.Value == "alternate" || l.Attribute("rel") == null);
            if (altLink != null)
            {
                link = altLink.Attribute("href")?.Value?.Trim() ?? "";
            }
            if (string.IsNullOrWhiteSpace(link) && links.Count > 0)
            {
                link = links[0].Attribute("href")?.Value?.Trim() ?? "";
            }

            string author = "";
            var authorEl = entry.Element(ns + "author") ?? entry.Element("author");
            if (authorEl != null)
            {
                author = authorEl.Element(ns + "name")?.Value?.Trim() ?? authorEl.Element("name")?.Value?.Trim() ?? "";
            }

            DateTime published = DateTime.UtcNow;
            string dateStr = entry.Element(ns + "published")?.Value ?? entry.Element("published")?.Value ??
                             entry.Element(ns + "updated")?.Value ?? entry.Element("updated")?.Value ?? "";

            if (!string.IsNullOrWhiteSpace(dateStr))
            {
                if (DateTime.TryParse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var dt))
                {
                    published = dt;
                }
                else if (DateTime.TryParse(dateStr, out dt))
                {
                    published = dt.ToUniversalTime();
                }
            }

            string contentHtml = entry.Element(ns + "content")?.Value ?? entry.Element("content")?.Value ??
                                 entry.Element(ns + "summary")?.Value ?? entry.Element("summary")?.Value ?? "";
            string contentClean = StripHtmlToPlainText(contentHtml);

            return new NewsArticle
            {
                FeedId = feedId,
                FeedName = feedName,
                Title = title,
                Url = link,
                Author = author,
                PublishedUtc = published,
                ContentHtml = contentHtml,
                ContentClean = contentClean
            };
        }

        public static List<NewsArticle> ParseJsonFeed(string jsonContent, string feedId, string feedName)
        {
            var articles = new List<NewsArticle>();

            try
            {
                using var doc = JsonDocument.Parse(jsonContent);
                var root = doc.RootElement;

                if (root.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in items.EnumerateArray())
                    {
                        string title = item.TryGetProperty("title", out var t) ? t.GetString() ?? "" : "";
                        string url = item.TryGetProperty("url", out var u) ? u.GetString() ?? "" : "";
                        string author = "";
                        if (item.TryGetProperty("authors", out var authors) && authors.ValueKind == JsonValueKind.Array && authors.GetArrayLength() > 0)
                        {
                            var first = authors[0];
                            if (first.TryGetProperty("name", out var aName)) author = aName.GetString() ?? "";
                        }

                        DateTime published = DateTime.UtcNow;
                        if (item.TryGetProperty("date_published", out var dp) && DateTime.TryParse(dp.GetString(), out var dt))
                        {
                            published = dt.ToUniversalTime();
                        }

                        string contentHtml = "";
                        if (item.TryGetProperty("content_html", out var ch)) contentHtml = ch.GetString() ?? "";
                        else if (item.TryGetProperty("summary", out var sm)) contentHtml = sm.GetString() ?? "";

                        string contentClean = StripHtmlToPlainText(contentHtml);

                        articles.Add(new NewsArticle
                        {
                            FeedId = feedId,
                            FeedName = feedName,
                            Title = title,
                            Url = url,
                            Author = author,
                            PublishedUtc = published,
                            ContentHtml = contentHtml,
                            ContentClean = contentClean
                        });
                    }
                }
            }
            catch { }

            return articles;
        }

        public static string StripHtmlToPlainText(string html)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;

            try
            {
                // Decode common entities
                string text = WebUtility.HtmlDecode(html);

                // Convert <p>, <br>, <li>, <div>, <h1>-<h6> to line breaks
                text = Regex.Replace(text, @"<(p|br|div|tr|h[1-6])[^>]*>", "\r\n", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"<li[^>]*>", "\r\n• ", RegexOptions.IgnoreCase);

                // Strip scripts and styles completely
                text = Regex.Replace(text, @"<script[^>]*>[\s\S]*?</script>", "", RegexOptions.IgnoreCase);
                text = Regex.Replace(text, @"<style[^>]*>[\s\S]*?</style>", "", RegexOptions.IgnoreCase);

                // Strip all remaining HTML tags
                text = Regex.Replace(text, @"<[^>]+>", " ");

                // Normalize whitespace
                text = Regex.Replace(text, @"[ \t]+", " ");
                text = Regex.Replace(text, @"(\r\n|\r|\n){3,}", "\r\n\r\n");

                return text.Trim();
            }
            catch
            {
                return html;
            }
        }

        private static string CleanText(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            return WebUtility.HtmlDecode(text).Trim();
        }

        public static List<NewsFeed> ParseOpml(string opmlXml)
        {
            var feeds = new List<NewsFeed>();

            try
            {
                var doc = XDocument.Parse(opmlXml);
                var outlines = doc.Descendants("outline");

                foreach (var outline in outlines)
                {
                    string xmlUrl = outline.Attribute("xmlUrl")?.Value?.Trim() ?? "";
                    if (!string.IsNullOrWhiteSpace(xmlUrl))
                    {
                        string title = outline.Attribute("title")?.Value?.Trim() ??
                                       outline.Attribute("text")?.Value?.Trim() ??
                                       "Imported Feed";
                        string htmlUrl = outline.Attribute("htmlUrl")?.Value?.Trim() ?? "";

                        // Determine category from parent outline if nested
                        string categoryName = outline.Parent?.Attribute("text")?.Value ?? outline.Parent?.Attribute("title")?.Value ?? "General";
                        FeedCategory category = Enum.TryParse<FeedCategory>(categoryName, true, out var cat) ? cat : FeedCategory.General;

                        feeds.Add(new NewsFeed
                        {
                            Name = title,
                            Url = xmlUrl,
                            WebUrl = htmlUrl,
                            Category = category,
                            IsEnabled = true
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[OPML] Parse error: {ex.Message}");
            }

            return feeds;
        }

        public static string GenerateOpml(IEnumerable<NewsFeed> feeds)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            sb.AppendLine("<opml version=\"2.0\">");
            sb.AppendLine("  <head>");
            sb.AppendLine("    <title>Kerkenez News Subscriptions</title>");
            sb.AppendLine($"    <dateCreated>{DateTime.UtcNow:R}</dateCreated>");
            sb.AppendLine("  </head>");
            sb.AppendLine("  <body>");

            var grouped = feeds.GroupBy(f => f.Category);
            foreach (var group in grouped)
            {
                sb.AppendLine($"    <outline text=\"{SecurityEscape(group.Key.ToString())}\">");
                foreach (var feed in group)
                {
                    sb.AppendLine($"      <outline type=\"rss\" text=\"{SecurityEscape(feed.Name)}\" title=\"{SecurityEscape(feed.Name)}\" xmlUrl=\"{SecurityEscape(feed.Url)}\" htmlUrl=\"{SecurityEscape(feed.WebUrl)}\" />");
                }
                sb.AppendLine("    </outline>");
            }

            sb.AppendLine("  </body>");
            sb.AppendLine("</opml>");
            return sb.ToString();
        }

        private static string SecurityEscape(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return System.Security.SecurityElement.Escape(text);
        }
    }
}
