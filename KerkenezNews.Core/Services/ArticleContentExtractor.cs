using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace KerkenezNews.Services
{
    internal static class ArticleContentExtractor
    {
        private const string GlobalNonContentSelector =
            "script, style, noscript, svg, nav, footer, aside, form, button, input, select, textarea, " +
            "iframe, video, audio, canvas, picture, source, template, dialog, [hidden], [aria-hidden='true'], " +
            "[role='navigation'], [role='banner'], [role='contentinfo'], [role='complementary'], [role='search'], " +
            "[role='dialog'], [role='menu'], [role='menubar']";

        private static readonly HashSet<string> CandidateAncestorTags = new(StringComparer.OrdinalIgnoreCase)
        {
            "DIV", "ARTICLE", "MAIN", "SECTION", "TD"
        };

        private static readonly HashSet<string> InlineSpacingTags = new(StringComparer.OrdinalIgnoreCase)
        {
            "SPAN", "A", "EM", "STRONG", "B", "I", "SMALL", "TIME", "ABBR", "CITE", "MARK"
        };

        private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
        private static readonly Regex InlineHiddenStyleRegex = new(
            @"(?:^|;)\s*(?:display\s*:\s*none|visibility\s*:\s*hidden)\b",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // Conservative class/id patterns for global chrome pruning.
        // Negative lookbehinds avoid matching wrapper flags like "has-sidebar", "with-sidebar", "no-menu".
        private static readonly Regex UnlikelyCandidateRegex = new(
            @"(?<![a-z0-9-])(?<!has-|with-|no-|is-|show-|hide-)(?:" +
            @"top[-_]?menu|mega[-_]?menu|mobile[-_]?menu|main[-_]?menu|sub[-_]?menu|menu[-_]?dropdown|" +
            @"navbar|nav[-_]?bar|navigation|site[-_]?header|site[-_]?footer|page[-_]?header|page[-_]?footer|" +
            @"breadcrumb|weather|search[-_]?box|searchbox|search[-_]?container|" +
            @"cookie|consent|gdpr|newsletter|subscribe|paywall|modal|popup|overlay|drawer|offcanvas|progress[-_]?bar|" +
            @"sidebar|side[-_]?bar|related[-_]?news|related[-_]?posts|related[-_]?articles|more[-_]?on[-_]?this[-_]?story|" +
            @"recommended|last[-_]?news|latest[-_]?news|most[-_]?read|popular[-_]?news|trending|" +
            @"next[-_]?news|prev[-_]?news|news[-_]?tags|tag[-_]?list|tags[-_]?container|" +
            @"share|social|comments|comment[-_]?list|advert|ads[-_]?container|ad[-_]?slot|ad[-_]?wrapper|banner[-_]?ad|" +
            @"promo|sponsor|outbrain|taboola|footer[-_]?widget|header[-_]?widget|" +
            @"header|footer|menu|nav" +
            @")(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        // High-confidence inline widget tokens that should be removed even when inside/named with "news"/"article".
        private static readonly Regex HardWidgetTokenRegex = new(
            @"(?<![a-z0-9-])(?<!has-|with-|no-)(?:" +
            @"related[-_]?news|related[-_]?posts|related[-_]?articles|more[-_]?on[-_]?this[-_]?story|" +
            @"next[-_]?news|prev[-_]?news|last[-_]?news|latest[-_]?news|news[-_]?tags|tag[-_]?list|tags[-_]?container|" +
            @"ads[-_]?container|ad[-_]?slot|ad[-_]?wrapper|banner[-_]?ad|progress[-_]?bar|" +
            @"share|social|comments|comment[-_]?list|sidebar|side[-_]?bar|outbrain|taboola|" +
            @"top[-_]?menu|mega[-_]?menu|mobile[-_]?menu|menu[-_]?dropdown|breadcrumb|weather|newsletter|subscribe" +
            @")(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex PositiveCandidateRegex = new(
            @"(?<![a-z0-9-])(?:" +
            @"article[-_]?body|story[-_]?body|post[-_]?content|entry[-_]?content|" +
            @"article[-_]?content|article__content|story[-_]?content|main[-_]?content|" +
            @"news[-_]?content|news[-_]?detail|news[-_]?body|haber[-_]?metni|haber[-_]?detay|" +
            @"content[-_]?body|body[-_]?text|article|story|detay|icerik" +
            @")(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex NegativeCandidateRegex = new(
            @"(?<![a-z0-9-])(?<!has-|with-|no-)(?:" +
            @"menu|nav|sidebar|side[-_]?bar|widget|footer|header|related|comment|share|social|promo|ad|ads|banner|meta|author[-_]?bio|tag|tags" +
            @")(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex InContainerWidgetRegex = new(
            @"(?<![a-z0-9-])(?<!has-|with-|no-)(?:" +
            @"related|more[-_]?on|tags|tag[-_]?list|news[-_]?tags|share|social|newsletter|subscribe|" +
            @"promo|advert|ad[-_]?slot|ad[-_]?wrapper|ads[-_]?container|next[-_]?news|video[-_]?embed|" +
            @"breadcrumb|topic[-_]?list|links[-_]?list" +
            @")(?![a-z0-9-])",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex TrailingRelatedHeadingRegex = new(
            @"^(?:more\s+on\s+this\s+story|related\s+(?:topics?|stor(?:y|ies)|articles?|news|links?)|" +
            @"read\s+more|also\s+read|recommended(?:\s+for\s+you)?|latest\s+news|most\s+read|" +
            @"ilgili\s+haberler|benzer\s+haberler|önerilen\s+haberler|son\s+haberler|etiketler|çok\s+okunanlar)\s*:?$",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex PureMarkdownLinkBulletRegex = new(
            @"^\s*(?:[-*+•]|\d+[.)])\s*\[[^\]]+\]\([^)]+\)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex BulletLineRegex = new(
            @"^\s*(?:[-*+•]|\d+[.)])\s+(.+?)\s*$",
            RegexOptions.Compiled);

        private static readonly Regex BareBulletLineRegex = new(
            @"^\s*(?:[-*+•])\s*$",
            RegexOptions.Compiled);

        private static readonly Regex MarkdownLinkOrImageRegex = new(
            @"!?\[([^\]]*)\]\((?:<[^>]+>|[^)]+)\)",
            RegexOptions.Compiled);

        private static readonly Regex SentencePunctuationRegex = new(
            @"[,.;!?]",
            RegexOptions.Compiled);

        private static readonly string[] PhotoCreditPrefixes =
        {
            "Image copyright",
            "Image caption",
            "Image source",
            "Getty Images",
            "Photograph:",
            "Photo:",
            "Credit:",
            "Fotoğraf:",
            "Kaynak:"
        };

        private static readonly HashSet<string> ExactPhotoCreditTokens = new(StringComparer.OrdinalIgnoreCase)
        {
            "AA", "İHA", "DHA", "Reuters", "AFP", "AP", "EPA"
        };

        private static readonly string[] BoilerplatePrefixes =
        {
            "Cookie",
            "Sign up",
            "Follow us",
            "Image copyright",
            "Image caption",
            "Image source",
            "Getty Images",
            "Copyright ",
            "Share this",
            "Advertisement",
            "Related Topics",
            "More on this story",
            "Fotoğraf:",
            "İlgili Haberler",
            "Son Haberler",
            "Etiketler:",
            "Paylaş",
            "Abone ol",
            "Çerez"
        };

        private static readonly string[] SemanticFallbackSelectors =
        {
            "article",
            "[itemprop='articleBody']",
            ".news-content",
            ".article-body",
            ".story-body",
            ".entry-content",
            ".post-content",
            ".article__content",
            ".article-content",
            ".story-content",
            ".main-content",
            "#article-body",
            "#story-body",
            "#post-content",
            "#entry-content",
            "#main-content",
            "main",
            "[role='main']"
        };

        internal static string ExtractArticleMarkdown(
            string html,
            string? baseUrl,
            Func<string, string> htmlToMarkdownConverter)
        {
            if (string.IsNullOrWhiteSpace(html)) return string.Empty;

            Uri? baseUri = null;
            if (!string.IsNullOrWhiteSpace(baseUrl))
            {
                Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out baseUri);
            }

            try
            {
                var parser = new HtmlParser();
                var doc = parser.ParseDocument(html);

                // Stage 0: Extract metadata before mutating DOM
                string metaDescription = ExtractMetaDescription(doc);
                string pageTitle = ExtractPageTitle(doc);
                string jsonLdBody = ExtractJsonLdArticleBody(doc);

                // Stage 1: Global chrome pruning
                PruneGlobalChrome(doc);

                // Stage 2: Readability-style container scoring
                IElement? container = SelectBestContainerByScoring(doc);
                if (container == null)
                {
                    container = SelectSemanticFallbackContainer(doc);
                }

                string markdown = string.Empty;
                string plain = string.Empty;

                if (container != null)
                {
                    CleanArticleContainerDom(container, baseUri, pageTitle);
                    markdown = PostProcessMarkdown(htmlToMarkdownConverter(container.InnerHtml));
                    plain = LlmSummarizerService.StripMarkdownToPlainText(markdown);
                }

                // Fallback 2: JSON-LD NewsArticle.articleBody
                if (plain.Length < 120 && !string.IsNullOrWhiteSpace(jsonLdBody) && jsonLdBody.Length >= 100)
                {
                    string ldMarkdown = NormalizeJsonLdBody(jsonLdBody);
                    string ldPlain = LlmSummarizerService.StripMarkdownToPlainText(ldMarkdown);
                    if (ldPlain.Length > plain.Length)
                    {
                        markdown = ldMarkdown;
                        plain = ldPlain;
                    }
                }

                // Fallback 3: Pruned body (never raw unfiltered body)
                if (plain.Length < 100 && doc.Body != null && container != doc.Body)
                {
                    CleanArticleContainerDom(doc.Body, baseUri, pageTitle);
                    string bodyHtml = doc.Body.InnerHtml;
                    string bodyMarkdown = bodyHtml.Length <= 50000
                        ? PostProcessMarkdown(htmlToMarkdownConverter(bodyHtml))
                        : TruncateWithEllipsis(FeedParserService.StripHtmlToPlainText(bodyHtml), 3500);
                    string bodyPlain = LlmSummarizerService.StripMarkdownToPlainText(bodyMarkdown);

                    if (bodyPlain.Length > plain.Length)
                    {
                        markdown = bodyMarkdown;
                        plain = bodyPlain;
                    }
                }

                if (plain.Length >= 100)
                {
                    return markdown;
                }

                // Fallback 4: meta description preview
                if (!string.IsNullOrWhiteSpace(metaDescription) && metaDescription.Length > 40)
                {
                    if (plain.Length >= 25)
                    {
                        return $"{metaDescription}\r\n\r\n{markdown}";
                    }
                    return $"{metaDescription}\r\n\r\n[Note: Limited text preview available. Click '🌐 Open in Browser' to view the full page.]";
                }

                if (plain.Length >= 25)
                {
                    return markdown;
                }

                if (container != null)
                {
                    string fallback = FeedParserService.StripHtmlToPlainText(container.InnerHtml);
                    if (fallback.Length > 100)
                    {
                        return TruncateWithEllipsis(fallback, 3500);
                    }
                }

                return string.Empty;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[ArticleContentExtractor] Extraction error: {ex.Message}");
                string fallback = FeedParserService.StripHtmlToPlainText(html);
                return fallback.Length > 100 ? TruncateWithEllipsis(fallback, 3500) : string.Empty;
            }
        }

        internal static string CleanFragmentDomAndConvert(
            IElement body,
            Uri? baseUri,
            Func<string, string> htmlToMarkdownConverter)
        {
            foreach (var el in body.QuerySelectorAll("script, style, noscript, svg, iframe, video, audio, canvas, picture, source, form, button").ToList())
            {
                el.Remove();
            }

            CleanCommonMediaAndLinks(body, baseUri);
            return PostProcessMarkdown(htmlToMarkdownConverter(body.InnerHtml));
        }

        internal static string PostProcessMarkdown(string markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;

            string text = markdown.Replace("\r\n", "\n").Replace('\r', '\n');

            // Remove stray empty markdown links/images such as []() or ![](...)
            text = Regex.Replace(text, @"!?\[\s*\]\([^)]*\)", string.Empty);

            var cleanedLines = new List<string>();
            bool inCodeBlock = false;
            foreach (string rawLine in text.Split('\n'))
            {
                string trimmedEnd = rawLine.TrimEnd();
                string trimmed = trimmedEnd.Trim();

                if (trimmed.StartsWith("```", StringComparison.Ordinal) || trimmed.StartsWith("~~~", StringComparison.Ordinal))
                {
                    inCodeBlock = !inCodeBlock;
                    cleanedLines.Add(trimmedEnd);
                    continue;
                }

                if (!inCodeBlock)
                {
                    if (BareBulletLineRegex.IsMatch(trimmedEnd))
                    {
                        continue;
                    }

                    if (IsBoilerplateLine(trimmed))
                    {
                        continue;
                    }
                }

                cleanedLines.Add(trimmedEnd);
            }

            var trimmedLines = TrimEdgeNavigationRuns(cleanedLines);
            string joined = string.Join("\n", trimmedLines);
            joined = Regex.Replace(joined, @"\n{3,}", "\n\n").Trim();
            return string.IsNullOrEmpty(joined) ? string.Empty : joined.Replace("\n", "\r\n");
        }

        internal static List<string> TrimEdgeNavigationRuns(IReadOnlyList<string> lines)
        {
            if (lines.Count == 0) return new List<string>();

            var result = lines.ToList();

            // Trim leading navigation block: >= 3 consecutive bullet/short-label lines with >= 70% pure links or short labels
            int startIdx = FindFirstContentLineIndex(result);
            if (startIdx >= 0 && !IsFenceLine(result[startIdx]))
            {
                var runIndices = new List<int>();
                int navLikeCount = 0;
                int i = startIdx;
                while (i < result.Count)
                {
                    string trimmed = result[i].Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        // Allow single blank line only inside consecutive bullet lists
                        if (i + 1 < result.Count && PureMarkdownLinkBulletRegex.IsMatch(result[i + 1].Trim()))
                        {
                            i++;
                            continue;
                        }
                        break;
                    }

                    if (IsFenceLine(trimmed)) break;

                    if (IsLeadingNavLineCandidate(trimmed, out bool isNavLike))
                    {
                        runIndices.Add(i);
                        if (isNavLike) navLikeCount++;
                        i++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (runIndices.Count >= 3 && navLikeCount >= Math.Ceiling(runIndices.Count * 0.7))
                {
                    int cutEnd = runIndices[^1] + 1;
                    while (cutEnd < result.Count && string.IsNullOrWhiteSpace(result[cutEnd]))
                    {
                        cutEnd++;
                    }

                    // Only trim if meaningful content remains after the nav block
                    if (cutEnd < result.Count)
                    {
                        result.RemoveRange(0, cutEnd);
                    }
                }
            }

            // Trim trailing pure-link bullet run: >= 3 consecutive pure-link bullet lines at the very end
            int endIdx = result.Count - 1;
            while (endIdx >= 0 && string.IsNullOrWhiteSpace(result[endIdx])) endIdx--;

            if (endIdx >= 0)
            {
                int pureLinkCount = 0;
                int i = endIdx;
                while (i >= 0)
                {
                    string trimmed = result[i].Trim();
                    if (string.IsNullOrEmpty(trimmed))
                    {
                        if (i - 1 >= 0 && PureMarkdownLinkBulletRegex.IsMatch(result[i - 1].Trim()))
                        {
                            i--;
                            continue;
                        }
                        break;
                    }

                    if (IsFenceLine(trimmed)) break;

                    if (PureMarkdownLinkBulletRegex.IsMatch(trimmed))
                    {
                        pureLinkCount++;
                        i--;
                    }
                    else
                    {
                        break;
                    }
                }

                if (pureLinkCount >= 3)
                {
                    int cutStart = i + 1;
                    // Only trim if meaningful content remains before the trailing link list
                    bool hasEarlierContent = false;
                    for (int k = 0; k < cutStart; k++)
                    {
                        if (!string.IsNullOrWhiteSpace(result[k]))
                        {
                            hasEarlierContent = true;
                            break;
                        }
                    }

                    if (hasEarlierContent)
                    {
                        result.RemoveRange(cutStart, result.Count - cutStart);
                    }
                }
            }

            return result;
        }

        private static bool IsLeadingNavLineCandidate(string trimmedLine, out bool isNavLike)
        {
            isNavLike = false;

            if (PureMarkdownLinkBulletRegex.IsMatch(trimmedLine))
            {
                isNavLike = true;
                return true;
            }

            var bulletMatch = BulletLineRegex.Match(trimmedLine);
            if (!bulletMatch.Success)
            {
                return false;
            }

            string inner = StripInlineLinkSyntax(bulletMatch.Groups[1].Value).Trim();
            if (inner.Length == 0 || inner.Length > 45)
            {
                return false;
            }

            bool hasSentencePunct = inner.Contains('.') || inner.Contains('!') || inner.Contains('?') || inner.Contains(';');
            if (hasSentencePunct)
            {
                return false;
            }

            isNavLike = inner.Length <= 35;
            return true;
        }

        private static int FindFirstContentLineIndex(List<string> lines)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(lines[i])) return i;
            }
            return -1;
        }

        private static bool IsFenceLine(string trimmed)
        {
            return trimmed.StartsWith("```", StringComparison.Ordinal) ||
                   trimmed.StartsWith("~~~", StringComparison.Ordinal);
        }

        private static string ExtractMetaDescription(IHtmlDocument doc)
        {
            var metaEl = doc.QuerySelector("meta[property='og:description']")
                      ?? doc.QuerySelector("meta[name='description']");
            string? rawMeta = metaEl?.GetAttribute("content");
            return string.IsNullOrWhiteSpace(rawMeta) ? string.Empty : NormalizeText(WebUtility.HtmlDecode(rawMeta));
        }

        private static string ExtractPageTitle(IHtmlDocument doc)
        {
            string? ogTitle = doc.QuerySelector("meta[property='og:title']")?.GetAttribute("content");
            if (!string.IsNullOrWhiteSpace(ogTitle))
            {
                return NormalizeText(WebUtility.HtmlDecode(ogTitle));
            }

            string? h1Text = doc.QuerySelector("h1")?.TextContent;
            if (!string.IsNullOrWhiteSpace(h1Text))
            {
                return NormalizeText(WebUtility.HtmlDecode(h1Text));
            }

            string? title = doc.Title;
            return string.IsNullOrWhiteSpace(title) ? string.Empty : NormalizeText(WebUtility.HtmlDecode(title));
        }

        private static string ExtractJsonLdArticleBody(IHtmlDocument doc)
        {
            foreach (var script in doc.QuerySelectorAll("script[type='application/ld+json']"))
            {
                string raw = script.TextContent?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(raw)) continue;

                try
                {
                    using var jsonDoc = JsonDocument.Parse(raw);
                    string found = FindArticleBodyInJson(jsonDoc.RootElement);
                    if (!string.IsNullOrWhiteSpace(found))
                    {
                        return found;
                    }
                }
                catch
                {
                    // Ignore malformed JSON-LD blocks
                }
            }

            return string.Empty;
        }

        private static string FindArticleBodyInJson(JsonElement element)
        {
            if (element.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in element.EnumerateArray())
                {
                    string found = FindArticleBodyInJson(item);
                    if (!string.IsNullOrWhiteSpace(found)) return found;
                }
                return string.Empty;
            }

            if (element.ValueKind != JsonValueKind.Object)
            {
                return string.Empty;
            }

            if (IsArticleJsonLdType(element) &&
                element.TryGetProperty("articleBody", out var bodyProp) &&
                bodyProp.ValueKind == JsonValueKind.String)
            {
                string rawBody = bodyProp.GetString() ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(rawBody))
                {
                    return WebUtility.HtmlDecode(rawBody).Trim();
                }
            }

            if (element.TryGetProperty("@graph", out var graph))
            {
                return FindArticleBodyInJson(graph);
            }

            return string.Empty;
        }

        private static bool IsArticleJsonLdType(JsonElement obj)
        {
            if (!obj.TryGetProperty("@type", out var typeProp)) return false;

            if (typeProp.ValueKind == JsonValueKind.String)
            {
                return IsArticleTypeName(typeProp.GetString());
            }

            if (typeProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in typeProp.EnumerateArray())
                {
                    if (t.ValueKind == JsonValueKind.String && IsArticleTypeName(t.GetString()))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsArticleTypeName(string? typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return false;
            return typeName.Contains("Article", StringComparison.OrdinalIgnoreCase) ||
                   typeName.Contains("BlogPosting", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeJsonLdBody(string rawBody)
        {
            if (rawBody.Contains('<'))
            {
                return PostProcessMarkdown(FeedParserService.StripHtmlToPlainText(rawBody));
            }

            string normalized = rawBody.Replace("\r\n", "\n").Replace('\r', '\n');
            normalized = Regex.Replace(normalized, @"\n{3,}", "\n\n").Trim();
            return normalized.Replace("\n", "\r\n");
        }

        private static void PruneGlobalChrome(IHtmlDocument doc)
        {
            foreach (var el in doc.QuerySelectorAll(GlobalNonContentSelector).ToList())
            {
                el.Remove();
            }

            foreach (var header in doc.QuerySelectorAll("header").ToList())
            {
                if (header.Closest("article") == null)
                {
                    header.Remove();
                }
            }

            foreach (var el in doc.QuerySelectorAll("[style]").ToList())
            {
                if (el.Parent == null) continue;
                string style = el.GetAttribute("style") ?? string.Empty;
                if (InlineHiddenStyleRegex.IsMatch(style))
                {
                    el.Remove();
                }
            }

            foreach (var el in doc.QuerySelectorAll("*").ToList())
            {
                if (el.Parent == null) continue;
                string tag = el.TagName;
                if (string.Equals(tag, "HTML", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tag, "BODY", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string matchString = GetClassAndId(el);
                if (string.IsNullOrWhiteSpace(matchString)) continue;

                if (!UnlikelyCandidateRegex.IsMatch(matchString)) continue;

                bool isHardWidget = HardWidgetTokenRegex.IsMatch(matchString);
                if (!isHardWidget && PositiveCandidateRegex.IsMatch(matchString))
                {
                    continue;
                }

                // Safety guard: never delete a wrapper that clearly contains substantial article prose.
                if (!isHardWidget && HasSubstantialParagraphProse(el))
                {
                    continue;
                }

                el.Remove();
            }
        }

        private static bool HasSubstantialParagraphProse(IElement el)
        {
            int pTextLen = 0;
            foreach (var p in el.QuerySelectorAll("p"))
            {
                pTextLen += NormalizeText(p.TextContent).Length;
                if (pTextLen >= 400) break;
            }

            if (pTextLen < 400) return false;
            return GetLinkDensity(el) < 0.25;
        }

        private static IElement? SelectBestContainerByScoring(IHtmlDocument doc)
        {
            if (doc.Body == null) return null;

            var scores = new Dictionary<IElement, double>();

            void EnsureInitialized(IElement candidate)
            {
                if (scores.ContainsKey(candidate)) return;

                double initial = 0.0;
                string tag = candidate.TagName;
                if (string.Equals(tag, "ARTICLE", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tag, "MAIN", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(candidate.GetAttribute("itemprop"), "articleBody", StringComparison.OrdinalIgnoreCase))
                {
                    initial += 25.0;
                }

                string match = GetClassAndId(candidate);
                if (!string.IsNullOrWhiteSpace(match))
                {
                    if (PositiveCandidateRegex.IsMatch(match)) initial += 25.0;
                    if (NegativeCandidateRegex.IsMatch(match)) initial -= 25.0;
                }

                scores[candidate] = initial;
            }

            var contentNodes = new List<IElement>();
            foreach (var el in doc.Body.QuerySelectorAll("p, blockquote, div"))
            {
                string tag = el.TagName;
                if (string.Equals(tag, "DIV", StringComparison.OrdinalIgnoreCase))
                {
                    // Treat only leaf-ish text divs (no nested paragraph/section/article/list structure) as prose nodes
                    if (el.QuerySelector("p, div, article, section, ul, ol, table") != null) continue;
                }

                contentNodes.Add(el);
            }

            foreach (var node in contentNodes)
            {
                string text = NormalizeText(node.TextContent);
                if (text.Length < 25) continue;

                int linkLen = GetAnchorTextLength(node);
                if (linkLen / (double)text.Length > 0.6) continue;

                int punctCount = SentencePunctuationRegex.Matches(text).Count;
                double baseScore = 1.0 + punctCount + Math.Min(text.Length / 100.0, 5.0);

                var current = node.ParentElement;
                double[] weights = { 1.0, 0.7, 0.5, 0.35, 0.25, 0.15 };
                int level = 0;

                while (current != null && level < weights.Length)
                {
                    if (CandidateAncestorTags.Contains(current.TagName))
                    {
                        EnsureInitialized(current);
                        scores[current] += baseScore * weights[level];
                        level++;
                    }
                    else if (string.Equals(current.TagName, "BODY", StringComparison.OrdinalIgnoreCase))
                    {
                        EnsureInitialized(current);
                        scores[current] += baseScore * weights[level];
                        break;
                    }

                    current = current.ParentElement;
                }
            }

            IElement? best = null;
            double bestScore = double.NegativeInfinity;

            foreach (var kvp in scores)
            {
                var candidate = kvp.Key;
                string totalText = NormalizeText(candidate.TextContent);
                if (totalText.Length < 100) continue;

                int linkLen = GetAnchorTextLength(candidate);
                int nonLinkLen = totalText.Length - linkLen;
                if (nonLinkLen < 100) continue;

                double linkDensity = Math.Clamp(linkLen / (double)totalText.Length, 0.0, 1.0);
                if (linkDensity > 0.55) continue;

                double finalScore = kvp.Value * (1.0 - linkDensity);
                if (string.Equals(candidate.TagName, "BODY", StringComparison.OrdinalIgnoreCase))
                {
                    finalScore *= 0.5;
                }

                if (finalScore > bestScore)
                {
                    bestScore = finalScore;
                    best = candidate;
                }
            }

            if (best == null)
            {
                return null;
            }

            // Promotion pass: capture split multi-block articles (e.g. BBC React/Stack wrappers inside <article>)
            int bestNonLinkLen = GetNonLinkTextLength(best);
            var ancestor = best.ParentElement;
            while (ancestor != null && !string.Equals(ancestor.TagName, "BODY", StringComparison.OrdinalIgnoreCase))
            {
                bool isArticleTag = string.Equals(ancestor.TagName, "ARTICLE", StringComparison.OrdinalIgnoreCase);
                bool isArticleBodyProp = string.Equals(ancestor.GetAttribute("itemprop"), "articleBody", StringComparison.OrdinalIgnoreCase);
                string match = GetClassAndId(ancestor);
                bool isPositiveNonNegative = !string.IsNullOrWhiteSpace(match) &&
                                             PositiveCandidateRegex.IsMatch(match) &&
                                             !NegativeCandidateRegex.IsMatch(match);

                if (isArticleTag || isArticleBodyProp || isPositiveNonNegative)
                {
                    double ancestorDensity = GetLinkDensity(ancestor);
                    int ancestorNonLinkLen = GetNonLinkTextLength(ancestor);
                    if (ancestorDensity < 0.35 && ancestorNonLinkLen > bestNonLinkLen * 1.15)
                    {
                        best = ancestor;
                        bestNonLinkLen = ancestorNonLinkLen;
                        if (isArticleTag)
                        {
                            break;
                        }
                    }
                }

                ancestor = ancestor.ParentElement;
            }

            return best;
        }

        private static int GetNonLinkTextLength(IElement el)
        {
            int total = NormalizeText(el.TextContent).Length;
            int links = GetAnchorTextLength(el);
            return Math.Max(0, total - links);
        }

        private static IElement? SelectSemanticFallbackContainer(IHtmlDocument doc)
        {
            IElement? best = null;
            int bestNonLinkLen = 199;

            foreach (var selector in SemanticFallbackSelectors)
            {
                foreach (var el in doc.QuerySelectorAll(selector))
                {
                    string totalText = NormalizeText(el.TextContent);
                    if (totalText.Length < 200) continue;

                    double linkDensity = GetLinkDensity(el);
                    if (linkDensity >= 0.45) continue;

                    int nonLinkLen = totalText.Length - GetAnchorTextLength(el);
                    if (nonLinkLen > bestNonLinkLen)
                    {
                        bestNonLinkLen = nonLinkLen;
                        best = el;
                    }
                }
            }

            return best;
        }

        private static void CleanArticleContainerDom(IElement container, Uri? baseUri, string pageTitle)
        {
            // 1. Remove trailing/inline related-section headings and following link-heavy siblings
            foreach (var heading in container.QuerySelectorAll("h2, h3, h4").ToList())
            {
                if (heading.Parent == null) continue;
                string hText = NormalizeText(heading.TextContent);
                if (!TrailingRelatedHeadingRegex.IsMatch(hText)) continue;

                // Check if the heading + its link list live together inside a dedicated widget wrapper (e.g. BBC ComponentWrapper)
                bool removedWrapper = false;
                var wrapper = heading.ParentElement;
                for (int depth = 0; depth < 2 && wrapper != null && wrapper != container; depth++)
                {
                    string wrapTag = wrapper.TagName;
                    if ((string.Equals(wrapTag, "DIV", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(wrapTag, "SECTION", StringComparison.OrdinalIgnoreCase)) &&
                        wrapper.QuerySelector("pre, code") == null &&
                        wrapper.QuerySelectorAll("a").Length >= 2)
                    {
                        string wrapText = NormalizeText(wrapper.TextContent);
                        int wrapLinks = GetAnchorTextLength(wrapper);
                        int nonLinkExclHeading = Math.Max(0, wrapText.Length - wrapLinks - hText.Length);
                        double densityExcludingHeading = (wrapText.Length - hText.Length) > 0
                            ? wrapLinks / (double)(wrapText.Length - hText.Length)
                            : 0.0;

                        if (densityExcludingHeading >= 0.55 && nonLinkExclHeading < 80)
                        {
                            wrapper.Remove();
                            removedWrapper = true;
                            break;
                        }
                    }
                    wrapper = wrapper.ParentElement;
                }

                if (removedWrapper) continue;

                var next = heading.NextElementSibling;
                while (next != null)
                {
                    var after = next.NextElementSibling;
                    string nextTag = next.TagName;
                    if ((string.Equals(nextTag, "UL", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(nextTag, "OL", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(nextTag, "DIV", StringComparison.OrdinalIgnoreCase)) &&
                        GetLinkDensity(next) >= 0.55 &&
                        next.QuerySelector("pre, code") == null)
                    {
                        next.Remove();
                        next = after;
                        continue;
                    }
                    break;
                }

                heading.Remove();
            }

            // 2. Prune noisy inline widget blocks inside the winning container
            foreach (var el in container.QuerySelectorAll("div, section, ul, ol, aside, figure").ToList())
            {
                if (el == container || el.Parent == null) continue;
                if (el.Closest("pre, code") != null) continue;
                if (HasDataTable(el)) continue;

                string match = GetClassAndId(el);
                if (!string.IsNullOrWhiteSpace(match) && InContainerWidgetRegex.IsMatch(match))
                {
                    // Avoid wiping a large prose block that happens to contain a word like "social"
                    if (GetLinkDensity(el) >= 0.30 || NormalizeText(el.TextContent).Length < 400)
                    {
                        el.Remove();
                        continue;
                    }
                }

                string tag = el.TagName;
                if (string.Equals(tag, "UL", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tag, "OL", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(tag, "DIV", StringComparison.OrdinalIgnoreCase))
                {
                    int linkCount = el.QuerySelectorAll("a").Length;
                    if (linkCount >= 2)
                    {
                        string total = NormalizeText(el.TextContent);
                        int linkLen = GetAnchorTextLength(el);
                        int nonLinkLen = total.Length - linkLen;
                        double density = total.Length > 0 ? linkLen / (double)total.Length : 0.0;

                        if (density >= 0.60 && nonLinkLen < 80)
                        {
                            el.Remove();
                        }
                    }
                }
            }

            // 3. Remove duplicate leading <h1> if it matches the page title
            RemoveDuplicateLeadingH1(container, pageTitle);

            // 4. Remove standalone short credit-only paragraphs/spans/divs
            foreach (var el in container.QuerySelectorAll("p, span, div").ToList())
            {
                if (el.Parent == null || el == container) continue;
                if (el.Children.Length > 2 || el.QuerySelector("p, div, pre, code, ul, ol, table") != null) continue;

                string text = NormalizeText(el.TextContent);
                if (text.Length > 0 && text.Length < 120 && IsPhotoCreditText(text))
                {
                    el.Remove();
                }
            }

            // 5. Fix adjacent inline spans/anchors lacking whitespace (e.g. BBC bylines)
            EnsureInlineSiblingSpacing(container);

            // 6. Common media, figcaption, link, and empty element cleanup
            CleanCommonMediaAndLinks(container, baseUri);
        }

        private static void RemoveDuplicateLeadingH1(IElement container, string pageTitle)
        {
            var firstH1 = container.QuerySelector("h1");
            if (firstH1 == null) return;

            string h1Text = NormalizeText(firstH1.TextContent);
            if (string.IsNullOrWhiteSpace(h1Text))
            {
                firstH1.Remove();
                return;
            }

            // Only treat as leading if little prose precedes it
            if (string.IsNullOrWhiteSpace(pageTitle))
            {
                firstH1.Remove();
                return;
            }

            string normTitle = NormalizeForComparison(pageTitle);
            string normH1 = NormalizeForComparison(h1Text);
            if (normH1.Length >= 8 &&
                (normTitle.Contains(normH1, StringComparison.OrdinalIgnoreCase) ||
                 normH1.Contains(normTitle, StringComparison.OrdinalIgnoreCase)))
            {
                firstH1.Remove();
            }
        }

        private static void EnsureInlineSiblingSpacing(IElement container)
        {
            foreach (var parent in container.QuerySelectorAll("p, div, li, h1, h2, h3, h4, span, blockquote").ToList())
            {
                if (parent.Closest("pre, code") != null) continue;

                var children = parent.ChildNodes.ToList();
                for (int i = 0; i < children.Count - 1; i++)
                {
                    var current = children[i] as IElement;
                    var next = children[i + 1] as IElement;
                    if (current == null || next == null) continue;

                    if (!InlineSpacingTags.Contains(current.TagName) || !InlineSpacingTags.Contains(next.TagName))
                        continue;

                    string curText = current.TextContent ?? string.Empty;
                    string nextText = next.TextContent ?? string.Empty;
                    if (curText.Length == 0 || nextText.Length == 0) continue;

                    char lastChar = curText[^1];
                    char firstChar = nextText[0];
                    if (char.IsWhiteSpace(lastChar) || char.IsWhiteSpace(firstChar)) continue;

                    bool needsSpace = (char.IsLetterOrDigit(lastChar) || lastChar == ':' || lastChar == ',') &&
                                      char.IsLetterOrDigit(firstChar);
                    if (needsSpace && parent.Owner != null)
                    {
                        parent.InsertBefore(parent.Owner.CreateTextNode(" "), next);
                    }
                }
            }
        }

        private static void CleanCommonMediaAndLinks(IElement container, Uri? baseUri)
        {
            foreach (var img in container.QuerySelectorAll("img, picture, source, svg").ToList())
            {
                img.Remove();
            }

            foreach (var figcap in container.QuerySelectorAll("figcaption").ToList())
            {
                string cap = NormalizeText(figcap.TextContent);
                if (string.IsNullOrWhiteSpace(cap) || IsPhotoCreditText(cap))
                {
                    figcap.Remove();
                }
            }

            foreach (var anchor in container.QuerySelectorAll("a").ToList())
            {
                string text = NormalizeText(anchor.TextContent);
                string rawHref = anchor.GetAttribute("href")?.Trim() ?? string.Empty;

                if (string.IsNullOrWhiteSpace(text))
                {
                    anchor.Remove();
                    continue;
                }

                // Strip redundant title attribute so ReverseMarkdown outputs [text](url)
                anchor.RemoveAttribute("title");

                if (string.IsNullOrWhiteSpace(rawHref) ||
                    rawHref.StartsWith("#", StringComparison.Ordinal) ||
                    rawHref.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
                {
                    UnwrapElement(anchor);
                    continue;
                }

                if (baseUri != null &&
                    !rawHref.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                    !rawHref.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                    !rawHref.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) &&
                    !rawHref.StartsWith("www.", StringComparison.OrdinalIgnoreCase) &&
                    Uri.TryCreate(baseUri, rawHref, out var resolved))
                {
                    anchor.SetAttribute("href", resolved.AbsoluteUri);
                }
            }

            // Bottom-up removal of empty structural wrappers
            foreach (var emptyEl in container.QuerySelectorAll("figure, p, li, ul, ol, div").Reverse().ToList())
            {
                if (emptyEl == container || emptyEl.Parent == null) continue;
                if (emptyEl.Closest("pre, code, table") != null) continue;
                if (string.IsNullOrWhiteSpace(emptyEl.TextContent) && emptyEl.QuerySelector("hr, br, pre, code, table") == null)
                {
                    emptyEl.Remove();
                }
            }
        }

        private static bool HasDataTable(IElement el)
        {
            var tables = el.TagName.Equals("TABLE", StringComparison.OrdinalIgnoreCase)
                ? new[] { el }
                : el.QuerySelectorAll("table").ToArray();

            foreach (var table in tables)
            {
                if (table.QuerySelectorAll("tr").Length >= 2)
                {
                    return true;
                }
            }
            return false;
        }

        private static void UnwrapElement(IElement element)
        {
            var parent = element.Parent;
            if (parent == null)
            {
                element.Remove();
                return;
            }

            while (element.FirstChild != null)
            {
                parent.InsertBefore(element.FirstChild, element);
            }
            element.Remove();
        }

        private static string StripSurroundingBrackets(string text)
        {
            string trimmed = text.Trim();
            if (trimmed.Length >= 2 &&
                ((trimmed[0] == '[' && trimmed[^1] == ']') ||
                 (trimmed[0] == '(' && trimmed[^1] == ')')))
            {
                return trimmed.Substring(1, trimmed.Length - 2).Trim();
            }
            return trimmed;
        }

        private static bool IsPhotoCreditText(string text)
        {
            string unwrapped = StripSurroundingBrackets(text);
            foreach (var prefix in PhotoCreditPrefixes)
            {
                if (unwrapped.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return ExactPhotoCreditTokens.Contains(unwrapped);
        }

        private static bool IsBoilerplateLine(string trimmedLine)
        {
            if (string.IsNullOrEmpty(trimmedLine)) return false;

            string plain = LlmSummarizerService.StripMarkdownToPlainText(trimmedLine);
            if (string.IsNullOrWhiteSpace(plain) || plain.Length > 220) return false;

            string unwrapped = StripSurroundingBrackets(plain);
            foreach (var prefix in BoilerplatePrefixes)
            {
                if (unwrapped.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string GetClassAndId(IElement el)
        {
            string? cls = el.GetAttribute("class");
            string? id = el.GetAttribute("id");
            if (string.IsNullOrWhiteSpace(cls)) return id ?? string.Empty;
            if (string.IsNullOrWhiteSpace(id)) return cls;
            return cls + " " + id;
        }

        private static int GetAnchorTextLength(IElement el)
        {
            int len = 0;
            foreach (var a in el.QuerySelectorAll("a"))
            {
                len += NormalizeText(a.TextContent).Length;
            }
            return len;
        }

        private static double GetLinkDensity(IElement el)
        {
            int totalLen = NormalizeText(el.TextContent).Length;
            if (totalLen == 0) return 0.0;
            return Math.Clamp(GetAnchorTextLength(el) / (double)totalLen, 0.0, 1.0);
        }

        private static string NormalizeText(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            return WhitespaceRegex.Replace(text, " ").Trim();
        }

        private static string NormalizeForComparison(string text)
        {
            return Regex.Replace(text, @"[^\p{L}\p{N}]+", " ").Trim();
        }

        private static string StripInlineLinkSyntax(string text)
        {
            return MarkdownLinkOrImageRegex.Replace(text, "$1");
        }

        private static string TruncateWithEllipsis(string text, int maxLength)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= maxLength) return text;
            return text.Substring(0, maxLength).TrimEnd() + "...";
        }
    }
}
