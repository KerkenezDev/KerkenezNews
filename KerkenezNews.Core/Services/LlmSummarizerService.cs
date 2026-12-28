using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public sealed class AskMoreStreamResult
    {
        public bool Success { get; init; }
        public string Content { get; init; } = string.Empty;
        public bool WasStopped { get; init; }
    }

    public class LlmSummarizerService
    {
        private static readonly HttpClient HttpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };

        // Matches KerkenezDev/summarization-engine configs/prompts/news_batch.system.txt
        public const string DefaultBatchSystemPrompt =
            "Summarize EACH numbered news article separately in 2-3 concise Markdown bullets (**bold** key facts/figures) followed by '**Impact:** <1 sentence strategic context>'.\r\n" +
            "Separate each article with the exact marker '=== ARTICLE {N} ===' (1, 2, 3, ...). Output no greetings or extra headers.";

        public static string PrepareArticleBodyForSummary(string fullBody, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(fullBody))
                return "(No text content in this article)";

            string sanitized = SanitizeBodyForLlm(fullBody);
            if (string.IsNullOrWhiteSpace(sanitized))
                return "(No text content in this article)";

            if (maxChars <= 0 || sanitized.Length <= maxChars)
                return sanitized;

            const string middleMarker = "\r\n\r\n... [Middle article content truncated for AI context length limit] ...\r\n\r\n";

            if (maxChars < 240)
            {
                return sanitized.Substring(0, maxChars).TrimEnd() + "\r\n\r\n... [Remaining article content truncated for AI context length limit]";
            }

            // Smart head + tail truncation (~70% head for lead/core facts, ~30% tail for conclusion/outlook)
            int headBudget = (int)Math.Round(maxChars * 0.70);
            int tailBudget = Math.Max(60, maxChars - headBudget);

            int headEnd = FindCleanEndBoundary(sanitized, headBudget);
            int tailStart = FindCleanStartBoundary(sanitized, sanitized.Length - tailBudget);

            if (tailStart <= headEnd)
            {
                return sanitized;
            }

            string head = sanitized.Substring(0, headEnd).TrimEnd();
            string tail = sanitized.Substring(tailStart).TrimStart();
            return head + middleMarker + tail;
        }

        private static string SanitizeBodyForLlm(string fullBody)
        {
            bool hasMarkdownLinkOrImage =
                fullBody.Contains("](http", StringComparison.OrdinalIgnoreCase) ||
                fullBody.Contains("](mailto:", StringComparison.OrdinalIgnoreCase) ||
                fullBody.Contains("![", StringComparison.Ordinal);

            bool hasBulletLine =
                fullBody.StartsWith("- ", StringComparison.Ordinal) ||
                fullBody.StartsWith("* ", StringComparison.Ordinal) ||
                fullBody.StartsWith("• ", StringComparison.Ordinal) ||
                fullBody.Contains("\n- ", StringComparison.Ordinal) ||
                fullBody.Contains("\n* ", StringComparison.Ordinal) ||
                fullBody.Contains("\n• ", StringComparison.Ordinal);

            if (!hasMarkdownLinkOrImage && !hasBulletLine)
            {
                return fullBody;
            }

            bool usesCrLf = fullBody.Contains("\r\n", StringComparison.Ordinal);
            string normalized = fullBody.Replace("\r\n", "\n").Replace('\r', '\n');

            var trimmedLines = ArticleContentExtractor.TrimEdgeNavigationRuns(normalized.Split('\n'));
            string result = string.Join("\n", trimmedLines);

            // Strip Markdown images and unwrap Markdown links to label text so long URLs don't waste LLM tokens
            result = Regex.Replace(result, @"!\[([^\]]*)\]\((?:<[^>]+>|[^)]+)\)", "$1");
            result = Regex.Replace(result, @"\[([^\]]+)\]\((?:<[^>]+>|[^)]+)\)", "$1");

            result = Regex.Replace(result, @"\n{3,}", "\n\n").Trim();
            return usesCrLf ? result.Replace("\n", "\r\n") : result;
        }

        private static int FindCleanEndBoundary(string text, int maxEnd)
        {
            if (maxEnd >= text.Length) return text.Length;
            int searchFloor = Math.Max(0, maxEnd - Math.Min(200, maxEnd / 5));

            int paraIdx = text.LastIndexOf('\n', maxEnd - 1, maxEnd - searchFloor);
            if (paraIdx > searchFloor) return paraIdx;

            int sentenceIdx = text.LastIndexOf(". ", maxEnd - 1, maxEnd - searchFloor, StringComparison.Ordinal);
            if (sentenceIdx > searchFloor) return sentenceIdx + 1;

            int spaceIdx = text.LastIndexOf(' ', maxEnd - 1, maxEnd - searchFloor);
            if (spaceIdx > searchFloor) return spaceIdx;

            return maxEnd;
        }

        private static int FindCleanStartBoundary(string text, int minStart)
        {
            if (minStart <= 0) return 0;
            int searchCeiling = Math.Min(text.Length - 1, minStart + Math.Min(200, (text.Length - minStart) / 5));
            int count = searchCeiling - minStart;
            if (count <= 0) return minStart;

            int paraIdx = text.IndexOf('\n', minStart, count);
            if (paraIdx >= minStart) return paraIdx + 1;

            int spaceIdx = text.IndexOf(' ', minStart, count);
            if (spaceIdx >= minStart) return spaceIdx + 1;

            return minStart;
        }

        public async Task<string> SummarizeArticleAsync(
            NewsArticle article,
            AppSettings settings,
            CancellationToken ct = default,
            bool fastFailOnConnectionRefused = false)
        {
            if (settings.IsAiDisabled)
            {
                return string.Empty;
            }

            if (!fastFailOnConnectionRefused && !ValidateLocalBackendReady(settings, out string localErr))
            {
                return localErr;
            }

            string articleContentForLlm = PrepareArticleBodyForSummary(article.ContentClean, settings.MaxSummaryArticleChars);
            string systemPrompt = !string.IsNullOrWhiteSpace(settings.SystemPrompt)
                ? settings.SystemPrompt
                : AppSettings.CreateDefault().SystemPrompt;

            var userContent = $"Headline: {article.Title}\r\n" +
                              $"Source: {article.FeedName}\r\n" +
                              $"Published: {article.PublishedUtc:yyyy-MM-dd HH:mm UTC}\r\n" +
                              $"Article Content:\r\n{articleContentForLlm}";

            string endpointUrl = settings.GetEffectiveEndpointUrl();
            string modelName = settings.GetEffectiveModelName();
            string? apiKey = settings.GetEffectiveApiKey();

            double temperature;
            int tokenBudget;
            if (settings.IsKerkenezEngine)
            {
                (temperature, tokenBudget) = SummarizationEngineInstallerService.GetRecommendedSampling("news_summary", 0.2, 320);
            }
            else
            {
                temperature = settings.Temperature;
                tokenBudget = settings.MaxTokens > 0 ? settings.MaxTokens : 350;
            }

            var requestBody = new
            {
                model = modelName,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userContent }
                },
                temperature,
                max_tokens = tokenBudget,
                stream = false
            };

            string jsonPayload = JsonSerializer.Serialize(requestBody);

            const int maxRetries = 10;
            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                if (ct.IsCancellationRequested) return "(Summarization cancelled)";

                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                    request.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                    if (!string.IsNullOrWhiteSpace(apiKey))
                    {
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                    }

                    var response = await HttpClient.SendAsync(request, ct);

                    if (response.IsSuccessStatusCode)
                    {
                        string responseJson = await response.Content.ReadAsStringAsync(ct);
                        using var doc = JsonDocument.Parse(responseJson);

                        if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                        {
                            var firstChoice = choices[0];
                            if (firstChoice.TryGetProperty("message", out var msg))
                            {
                                string contentText = msg.TryGetProperty("content", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() ?? "" : "";
                                string reasoningText = msg.TryGetProperty("reasoning_content", out var rp) && rp.ValueKind == JsonValueKind.String ? rp.GetString() ?? "" : "";

                                string rawOutput = !string.IsNullOrWhiteSpace(contentText) ? contentText.Trim() : reasoningText.Trim();

                                if (string.IsNullOrWhiteSpace(rawOutput))
                                {
                                    return "(Empty response from LLM)";
                                }

                                return CleanLlmSummary(rawOutput);
                            }
                        }
                    }

                    if (response.StatusCode == (System.Net.HttpStatusCode)429)
                    {
                        string errBody = "";
                        try { errBody = await response.Content.ReadAsStringAsync(ct); } catch { }

                        int retryAfterSec = 25;
                        if (response.Headers.RetryAfter != null)
                        {
                            if (response.Headers.RetryAfter.Delta.HasValue)
                            {
                                retryAfterSec = (int)Math.Max(5, response.Headers.RetryAfter.Delta.Value.TotalSeconds);
                            }
                            else if (response.Headers.RetryAfter.Date.HasValue)
                            {
                                var diff = response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow;
                                retryAfterSec = (int)Math.Max(5, diff.TotalSeconds);
                            }
                        }

                        bool isDailyQuota = errBody.Contains("PerDay", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("per day", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("exceeded your current quota", StringComparison.OrdinalIgnoreCase);

                        throw new RateLimitExceededException(
                            isDailyQuota: isDailyQuota,
                            retryAfterSeconds: retryAfterSec,
                            message: $"Rate limit reached (HTTP 429). {(isDailyQuota ? "Daily quota exceeded." : "RPM limit hit.")}");
                    }

                    if (attempt < maxRetries - 1)
                    {
                        await Task.Delay(1500, ct);
                    }
                }
                catch (RateLimitExceededException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    bool fastFail = fastFailOnConnectionRefused && IsConnectionRefusedException(ex);
                    if (fastFail || attempt == maxRetries - 1 || ct.IsCancellationRequested)
                    {
                        return $"(Could not reach LLM backend: {ex.Message})";
                    }
                    await Task.Delay(1500, ct);
                }
            }

            return "(LLM timed out or failed to respond)";
        }

        public async Task SummarizeArticlesBatchAsync(
            System.Collections.Generic.List<NewsArticle> articles,
            AppSettings settings,
            CancellationToken ct = default)
        {
            if (articles == null || articles.Count == 0 || settings.IsAiDisabled)
            {
                return;
            }

            if (articles.Count == 1)
            {
                string singleSummary = await SummarizeArticleAsync(articles[0], settings, ct);
                if (!string.IsNullOrWhiteSpace(singleSummary))
                {
                    articles[0].Summary = singleSummary;
                }
                return;
            }

            if (!ValidateLocalBackendReady(settings, out string localErr))
            {
                foreach (var a in articles)
                {
                    a.Summary = localErr;
                }
                return;
            }

            string systemPrompt = DefaultBatchSystemPrompt;

            var sbUser = new StringBuilder();
            for (int i = 0; i < articles.Count; i++)
            {
                var a = articles[i];
                string cleanBody = PrepareArticleBodyForSummary(a.ContentClean, settings.MaxSummaryArticleChars);
                sbUser.AppendLine($"=== ARTICLE {i + 1} ===");
                sbUser.AppendLine($"Headline: {a.Title}");
                sbUser.AppendLine($"Source: {a.FeedName}");
                sbUser.AppendLine($"Published: {a.PublishedUtc:yyyy-MM-dd HH:mm UTC}");
                sbUser.AppendLine($"Article Content:\r\n{cleanBody}\r\n");
            }

            string endpointUrl = settings.GetEffectiveEndpointUrl();
            string modelName = settings.GetEffectiveModelName();
            string? apiKey = settings.GetEffectiveApiKey();

            // Multiply max tokens per article in the batch
            double temperature;
            int tokenBudget;
            if (settings.IsKerkenezEngine)
            {
                var (recTemp, recTokens) = SummarizationEngineInstallerService.GetRecommendedSampling("news_batch", 0.2, 768);
                temperature = recTemp;
                tokenBudget = Math.Max(recTokens, 320 * articles.Count);
            }
            else
            {
                temperature = settings.Temperature;
                int perArticleTokens = settings.MaxTokens > 0 ? settings.MaxTokens : 350;
                tokenBudget = perArticleTokens * articles.Count;
            }

            var requestBody = new
            {
                model = modelName,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = sbUser.ToString() }
                },
                temperature,
                max_tokens = tokenBudget,
                stream = false
            };

            string jsonPayload = JsonSerializer.Serialize(requestBody);

            const int maxRetries = 10;
            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                if (ct.IsCancellationRequested) return;

                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                    request.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                    if (!string.IsNullOrWhiteSpace(apiKey))
                    {
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                    }

                    var response = await HttpClient.SendAsync(request, ct);

                    if (response.IsSuccessStatusCode)
                    {
                        string responseJson = await response.Content.ReadAsStringAsync(ct);
                        using var doc = JsonDocument.Parse(responseJson);

                        if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
                        {
                            var firstChoice = choices[0];
                            if (firstChoice.TryGetProperty("message", out var msg))
                            {
                                string contentText = msg.TryGetProperty("content", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() ?? "" : "";
                                string reasoningText = msg.TryGetProperty("reasoning_content", out var rp) && rp.ValueKind == JsonValueKind.String ? rp.GetString() ?? "" : "";

                                string rawOutput = !string.IsNullOrWhiteSpace(contentText) ? contentText.Trim() : reasoningText.Trim();

                                if (!string.IsNullOrWhiteSpace(rawOutput))
                                {
                                    ParseBatchResponse(rawOutput, articles);
                                    return;
                                }
                            }
                        }
                    }

                    if (response.StatusCode == (System.Net.HttpStatusCode)429)
                    {
                        string errBody = "";
                        try { errBody = await response.Content.ReadAsStringAsync(ct); } catch { }

                        int retryAfterSec = 25;
                        if (response.Headers.RetryAfter != null)
                        {
                            if (response.Headers.RetryAfter.Delta.HasValue)
                            {
                                retryAfterSec = (int)Math.Max(5, response.Headers.RetryAfter.Delta.Value.TotalSeconds);
                            }
                            else if (response.Headers.RetryAfter.Date.HasValue)
                            {
                                var diff = response.Headers.RetryAfter.Date.Value - DateTimeOffset.UtcNow;
                                retryAfterSec = (int)Math.Max(5, diff.TotalSeconds);
                            }
                        }

                        bool isDailyQuota = errBody.Contains("PerDay", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("per day", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("insufficient_quota", StringComparison.OrdinalIgnoreCase) ||
                                            errBody.Contains("exceeded your current quota", StringComparison.OrdinalIgnoreCase);

                        throw new RateLimitExceededException(
                            isDailyQuota: isDailyQuota,
                            retryAfterSeconds: retryAfterSec,
                            message: $"Rate limit reached (HTTP 429). {(isDailyQuota ? "Daily quota exceeded." : "RPM limit hit.")}");
                    }

                    if (attempt < maxRetries - 1)
                    {
                        await Task.Delay(1500, ct);
                    }
                }
                catch (RateLimitExceededException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    if (attempt == maxRetries - 1 || ct.IsCancellationRequested)
                    {
                        foreach (var a in articles)
                        {
                            if (string.IsNullOrWhiteSpace(a.Summary))
                            {
                                a.Summary = $"(Could not reach LLM backend: {ex.Message})";
                            }
                        }
                        return;
                    }
                    await Task.Delay(1500, ct);
                }
            }
        }

        public static void ParseBatchResponse(
            string rawOutput,
            System.Collections.Generic.List<NewsArticle> articles)
        {
            if (string.IsNullOrWhiteSpace(rawOutput) || articles == null || articles.Count == 0)
                return;

            var pattern = new Regex(@"(?im)^\s*(?:={2,4}|-{2,4}|#{1,4})?\s*(?:Article|Haber)\s*#?\s*(\d+)\s*(?:={2,4}|-{2,4}|#{1,4}|:)?\s*$", RegexOptions.Multiline);
            var matches = pattern.Matches(rawOutput);

            if (matches.Count > 0)
            {
                for (int i = 0; i < matches.Count; i++)
                {
                    var m = matches[i];
                    int startIndex = m.Index + m.Length;
                    int endIndex = (i + 1 < matches.Count) ? matches[i + 1].Index : rawOutput.Length;
                    string block = rawOutput.Substring(startIndex, endIndex - startIndex).Trim();

                    if (int.TryParse(m.Groups[1].Value, out int articleNum) && articleNum >= 1 && articleNum <= articles.Count)
                    {
                        articles[articleNum - 1].Summary = CleanLlmSummary(block);
                    }
                }
            }
            else
            {
                if (articles.Count == 1)
                {
                    articles[0].Summary = CleanLlmSummary(rawOutput);
                }
                else
                {
                    var blocks = rawOutput.Split(new[] { "\r\n\r\n\r\n", "\n\n\n" }, StringSplitOptions.RemoveEmptyEntries);
                    for (int i = 0; i < Math.Min(articles.Count, blocks.Length); i++)
                    {
                        articles[i].Summary = CleanLlmSummary(blocks[i]);
                    }
                }
            }
        }

        public static string CleanLlmSummary(string rawLlmOutput)
        {
            if (string.IsNullOrWhiteSpace(rawLlmOutput)) return "(No summary)";

            string text = StripThinkingTags(rawLlmOutput).Trim();
            if (string.IsNullOrWhiteSpace(text)) return "(No summary)";

            // 1. Remove any Category line
            text = Regex.Replace(text, @"(?im)^\s*(?:\*{1,2})?(?:Category|Kategori)(?:\*{1,2})?\s*:\s*[^\r\n]*\r?\n?", "");

            // 2. Remove any Priority line
            text = Regex.Replace(text, @"(?im)^\s*Priority:\s*[1-3]\s*$", "");
            text = Regex.Replace(text, @"(?i)Priority:\s*[1-3]\s*", "");

            // 3. Remove leading "Summary:" or "**Summary:**" or "### Summary" headers
            text = Regex.Replace(text, @"^(?i)(?:\*{1,2}|#{1,4}\s*)?summary\s*:?(?:\*{1,2})?\s*[\r\n]*", "");
            text = Regex.Replace(text, @"^(?i)executive summary\s*:?\s*[\r\n]*", "");
            text = Regex.Replace(text, @"^(?i)key takeaways\s*:?\s*[\r\n]*", "");

            // 4. Ensure clean line breaks between squashed bullets: e.g. "site.• The incident" -> "site.\r\n• The incident"
            text = Regex.Replace(text, @"(?<=[^\r\n])\s*•\s*", "\r\n• ");

            // 5. Ensure clean line breaks before "Impact:" or "**Impact:**": e.g. "misalignments.**Impact:** This" -> "misalignments.\r\n\r\n**Impact:** This"
            text = Regex.Replace(text, @"(?<=[^\r\n*])\s*((?:\*{1,2})?Impact\s*:(?:\*{1,2})?\s*)", "\r\n\r\n$1", RegexOptions.IgnoreCase);

            // 6. Remove any leftover trailing or duplicate empty lines
            text = Regex.Replace(text, @"\r?\n{3,}", "\r\n\r\n");

            return text.Trim();
        }

        public static bool IsConnectionRefusedException(Exception? ex)
        {
            while (ex != null)
            {
                if (ex is SocketException se && se.SocketErrorCode == SocketError.ConnectionRefused)
                {
                    return true;
                }
                if (ex.Message.Contains("actively refused", StringComparison.OrdinalIgnoreCase) ||
                    ex.Message.Contains("No connection could be made", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
                ex = ex.InnerException;
            }
            return false;
        }

        public static bool IsErrorPlaceholderSummary(string? summary)
        {
            if (string.IsNullOrWhiteSpace(summary)) return true;
            string t = summary.Trim();
            return t.StartsWith("(Could not", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("(LLM ", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("(Empty", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("(Summarization", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("(No summary", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("Model file not found", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("No GGUF model", StringComparison.OrdinalIgnoreCase) ||
                   t.StartsWith("Kerkenez Engine is not installed", StringComparison.OrdinalIgnoreCase);
        }

        public static string StripMarkdownToPlainText(string? markdown)
        {
            if (string.IsNullOrWhiteSpace(markdown)) return string.Empty;

            string text = markdown.Replace("\r\n", "\n").Replace('\r', '\n');

            // Strip fenced code block delimiters while keeping inner code
            text = Regex.Replace(text, @"(?m)^\s*(?:```|~~~)[^\n]*\n?", "");

            // Images: keep non-empty alt text, drop empty-alt images
            text = Regex.Replace(text, @"!\[([^\]]*)\]\([^)]+\)", m => m.Groups[1].Value.Trim());

            // Markdown links: keep link label
            text = Regex.Replace(text, @"\[([^\]]+)\]\((?:<[^>]+>|[^)]+)\)", "$1");

            // Angle autolinks: unwrap
            text = Regex.Replace(text, @"<(https?://[^>\s]+|mailto:[^>\s]+)>", "$1", RegexOptions.IgnoreCase);

            // ATX headings and blockquotes
            text = Regex.Replace(text, @"(?m)^\s{0,3}#{1,6}\s+", "");
            text = Regex.Replace(text, @"(?m)^\s{0,3}>\s?", "");

            // Setext heading underlines & horizontal rules
            text = Regex.Replace(text, @"(?m)^\s*(?:={3,}|-{3,}|\*{3,}|_{3,})\s*$", "");

            // Table separator rows
            text = Regex.Replace(text, @"(?m)^\s*\|?(?:\s*:?-{2,}:?\s*\|)+\s*:?-{2,}:?\s*\|?\s*$", "");

            // Unordered list markers -> clean bullet
            text = Regex.Replace(text, @"(?m)^(\s*)[-*+]\s+", "$1• ");

            // Inline emphasis, strike, inline code
            text = Regex.Replace(text, @"`([^`]+)`", "$1");
            text = Regex.Replace(text, @"(\*\*\*|\*\*|~~)(.+?)\1", "$2");
            text = Regex.Replace(text, @"\*([^\*\n]+?)\*", "$1");
            text = Regex.Replace(text, @"(^|[^\w])(__|_)([^_\n]+?)\2([^\w]|$)", "$1$3$4");

            // Unescape backslash-escaped punctuation
            text = Regex.Replace(text, @"\\([\\`*_[\]()#+\-.!|~<>])", "$1");

            // Normalize blank lines and spaces
            text = Regex.Replace(text, @"[ \t]+\n", "\n");
            text = Regex.Replace(text, @"\n{3,}", "\n\n");

            return text.Trim().Replace("\n", Environment.NewLine);
        }

        public async Task<bool> TestConnectionAsync(AppSettings settings, CancellationToken ct = default)
        {
            try
            {
                string endpointUrl = settings.GetEffectiveEndpointUrl();
                string modelName = settings.GetEffectiveModelName();
                string? apiKey = settings.GetEffectiveApiKey();

                var testBody = new
                {
                    model = modelName,
                    messages = new[]
                    {
                        new { role = "user", content = "Say 'OK' if you can read this." }
                    },
                    max_tokens = 10
                };

                using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                request.Content = new StringContent(JsonSerializer.Serialize(testBody), Encoding.UTF8, "application/json");

                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                }

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                cts.CancelAfter(TimeSpan.FromSeconds(15));

                var response = await HttpClient.SendAsync(request, cts.Token);
                return response.IsSuccessStatusCode;
            }
            catch
            {
                return false;
            }
        }

        private static bool ValidateLocalBackendReady(AppSettings settings, out string errorMessage)
        {
            errorMessage = string.Empty;
            if (settings.IsKerkenezEngine)
            {
                var status = SummarizationEngineInstallerService.GetStatus();
                if (!status.IsInstalled)
                {
                    errorMessage = "Kerkenez Engine is not installed. Go to Settings > AI Engine to install it.";
                    return false;
                }
                return true;
            }

            if (!string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (string.IsNullOrWhiteSpace(settings.LlamaModelPath))
            {
                errorMessage = "No GGUF model selected. Go to Settings > AI Backend to select a model.";
                return false;
            }

            if (!File.Exists(settings.LlamaModelPath))
            {
                string fileName = Path.GetFileName(settings.LlamaModelPath);
                errorMessage = string.IsNullOrWhiteSpace(fileName)
                    ? "Model file not found. Please verify the GGUF model path in Settings."
                    : $"Model file not found ({fileName}). Please verify the GGUF model path in Settings.";
                return false;
            }

            return true;
        }

        public static List<ArticleLink> ExtractArticleLinks(NewsArticle article)
        {
            var results = new List<ArticleLink>();
            if (article == null) return results;

            var entries = new List<(string Label, string Url, int Quality, int Order)>();
            var indexByUrl = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            void TryAddLink(string? rawLabel, string? rawUrl)
            {
                if (string.IsNullOrWhiteSpace(rawUrl)) return;
                string url = rawUrl.Trim();
                if (url.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                {
                    url = "https://" + url;
                }

                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeMailto))
                {
                    return;
                }

                string cleanLabel = Regex.Replace((rawLabel ?? string.Empty).Trim(), @"\s+", " ");
                int quality;
                if (string.IsNullOrWhiteSpace(cleanLabel) ||
                    string.Equals(cleanLabel, "[Remote Content]", StringComparison.OrdinalIgnoreCase))
                {
                    quality = 0;
                    cleanLabel = string.IsNullOrWhiteSpace(uri.Host) ? url : uri.Host;
                }
                else if (cleanLabel.StartsWith("[Remote Content:", StringComparison.OrdinalIgnoreCase) ||
                         cleanLabel.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                         cleanLabel.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                         cleanLabel.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
                {
                    quality = 1;
                }
                else
                {
                    quality = 2;
                }

                cleanLabel = cleanLabel.Replace("[", "(").Replace("]", ")");
                if (cleanLabel.Length > 100)
                {
                    cleanLabel = cleanLabel.Substring(0, 97).TrimEnd() + "...";
                }

                if (indexByUrl.TryGetValue(url, out int existingIdx))
                {
                    if (quality > entries[existingIdx].Quality)
                    {
                        entries[existingIdx] = (cleanLabel, url, quality, entries[existingIdx].Order);
                    }
                    return;
                }

                indexByUrl[url] = entries.Count;
                entries.Add((cleanLabel, url, quality, entries.Count));
            }

            if (!string.IsNullOrWhiteSpace(article.Url))
            {
                string articleLabel = !string.IsNullOrWhiteSpace(article.FeedName)
                    ? $"Original Article ({article.FeedName})"
                    : "Original Article";
                TryAddLink(articleLabel, article.Url);
            }

            Uri? baseUri = null;
            if (!string.IsNullOrWhiteSpace(article.Url))
            {
                Uri.TryCreate(article.Url.Trim(), UriKind.Absolute, out baseUri);
            }

            if (!string.IsNullOrWhiteSpace(article.ContentHtml))
            {
                var anchorMatches = Regex.Matches(
                    article.ContentHtml,
                    @"<a\b[^>]*href\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))[^>]*>([\s\S]*?)</a>",
                    RegexOptions.IgnoreCase);

                foreach (Match m in anchorMatches)
                {
                    string rawHref = !string.IsNullOrEmpty(m.Groups[1].Value)
                        ? m.Groups[1].Value
                        : (!string.IsNullOrEmpty(m.Groups[2].Value) ? m.Groups[2].Value : m.Groups[3].Value);

                    string decodedHref = WebUtility.HtmlDecode(rawHref ?? string.Empty).Trim();
                    if (string.IsNullOrWhiteSpace(decodedHref) ||
                        decodedHref.StartsWith("#", StringComparison.Ordinal) ||
                        decodedHref.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string resolvedUrl = decodedHref;
                    if (baseUri != null &&
                        !decodedHref.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                        !decodedHref.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                        !decodedHref.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) &&
                        !decodedHref.StartsWith("www.", StringComparison.OrdinalIgnoreCase) &&
                        Uri.TryCreate(baseUri, decodedHref, out var resolvedUri))
                    {
                        resolvedUrl = resolvedUri.AbsoluteUri;
                    }

                    string innerHtml = m.Groups[4].Value;
                    string innerText = WebUtility.HtmlDecode(Regex.Replace(innerHtml, @"<[^>]+>", " "));
                    TryAddLink(innerText, resolvedUrl);
                }
            }

            if (!string.IsNullOrWhiteSpace(article.ContentClean))
            {
                var mdLinkMatches = Regex.Matches(article.ContentClean, @"\[([^\]]+)\]\((https?://[^\s)]+|mailto:[^\s)]+)\)", RegexOptions.IgnoreCase);
                foreach (Match m in mdLinkMatches)
                {
                    TryAddLink(m.Groups[1].Value, m.Groups[2].Value);
                }

                var urlMatches = Regex.Matches(article.ContentClean, @"https?://[^\s<>""'{}|\^\[\]`]+", RegexOptions.IgnoreCase);
                foreach (Match m in urlMatches)
                {
                    string trimmed = m.Value.TrimEnd('.', ',', ';', ':', '!', '?', ')');
                    TryAddLink(null, trimmed);
                }
            }

            foreach (var entry in entries
                .OrderByDescending(e => e.Quality)
                .ThenBy(e => e.Order)
                .Take(50))
            {
                results.Add(new ArticleLink
                {
                    Text = entry.Label,
                    Url = entry.Url
                });
            }

            return results;
        }

        public static string BuildArticleLinksContext(NewsArticle article)
        {
            var links = ExtractArticleLinks(article);
            if (links.Count == 0) return string.Empty;

            var sb = new StringBuilder();
            const int maxContextChars = 4000;
            foreach (var link in links)
            {
                string line = $"- [{link.Text}]({link.Url})";
                if (sb.Length > 0 && sb.Length + line.Length + 2 > maxContextChars)
                {
                    break;
                }
                if (sb.Length > 0) sb.AppendLine();
                sb.Append(line);
            }

            return sb.ToString();
        }

        private static string BuildArticlePromptBlock(NewsArticle article, AppSettings settings)
        {
            string articleContentForLlm = PrepareArticleBodyForSummary(article.ContentClean, settings.MaxSummaryArticleChars);
            string linksContext = BuildArticleLinksContext(article);

            var sb = new StringBuilder();
            sb.AppendLine("Article Details:");
            sb.AppendLine($"Headline: {article.Title}");
            sb.AppendLine($"Source: {article.FeedName}");
            if (!string.IsNullOrWhiteSpace(article.Author))
            {
                sb.AppendLine($"Author: {article.Author}");
            }
            sb.AppendLine($"Published: {article.PublishedUtc:yyyy-MM-dd HH:mm UTC}");
            if (!string.IsNullOrWhiteSpace(article.Url))
            {
                sb.AppendLine($"Article URL: {article.Url}");
            }

            sb.AppendLine();
            sb.AppendLine("Article Content:");
            sb.AppendLine(articleContentForLlm);
            sb.AppendLine();
            sb.AppendLine("Links in this article:");
            sb.Append(string.IsNullOrWhiteSpace(linksContext) ? "(None)" : linksContext);
            return sb.ToString();
        }

        public async Task<string> AskAboutArticleAsync(
            NewsArticle article,
            string userQuestion,
            AppSettings settings,
            CancellationToken ct = default,
            bool fastFailOnConnectionRefused = false)
        {
            if (string.IsNullOrWhiteSpace(userQuestion))
            {
                return string.Empty;
            }

            var result = await AskAboutArticleChatStreamAsync(
                article,
                new[] { new AskMoreTurn { Question = userQuestion } },
                settings,
                onVisibleTextUpdated: null,
                ct,
                fastFailOnConnectionRefused: fastFailOnConnectionRefused);

            return result.Content;
        }

        public async Task<AskMoreStreamResult> AskAboutArticleChatStreamAsync(
            NewsArticle article,
            IReadOnlyList<AskMoreTurn> turns,
            AppSettings settings,
            Action<string>? onVisibleTextUpdated = null,
            CancellationToken ct = default,
            bool fastFailOnConnectionRefused = false)
        {
            if (settings.IsAiDisabled)
            {
                return new AskMoreStreamResult { Success = false, Content = "AI features are currently disabled in Settings." };
            }

            if (turns == null || turns.Count == 0 || string.IsNullOrWhiteSpace(turns[turns.Count - 1].Question))
            {
                return new AskMoreStreamResult { Success = false, Content = string.Empty };
            }

            if (!fastFailOnConnectionRefused && !ValidateLocalBackendReady(settings, out string modelError))
            {
                return new AskMoreStreamResult { Success = false, Content = modelError };
            }

            string systemPrompt = !string.IsNullOrWhiteSpace(settings.AskMoreSystemPrompt)
                ? settings.AskMoreSystemPrompt
                : AppSettings.CreateDefault().AskMoreSystemPrompt;

            var messages = new List<object>
            {
                new { role = "system", content = systemPrompt }
            };

            string articleBlock = BuildArticlePromptBlock(article, settings);

            for (int i = 0; i < turns.Count; i++)
            {
                var turn = turns[i];
                string q = (turn.Question ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(q)) continue;

                string userContent = i == 0
                    ? $"{articleBlock}\r\n\r\nUser Question:\r\n{q}"
                    : q;
                messages.Add(new { role = "user", content = userContent });

                bool isFinalTurn = (i == turns.Count - 1);
                if (!isFinalTurn && !turn.IsError && !string.IsNullOrWhiteSpace(turn.Answer))
                {
                    messages.Add(new { role = "assistant", content = turn.Answer });
                }
            }

            double askTemp;
            int tokenBudget;
            if (settings.IsKerkenezEngine)
            {
                (askTemp, tokenBudget) = SummarizationEngineInstallerService.GetRecommendedSampling("ask_more", 0.0, 1024);
            }
            else
            {
                // Keep temperature minimal (0.0) so answers stay strictly grounded in the article
                askTemp = 0.0;
                tokenBudget = Math.Max(settings.MaxTokens > 0 ? settings.MaxTokens : 350, 1024);
            }

            return await SendStreamingChatCompletionAsync(
                settings,
                messages.ToArray(),
                askTemp,
                tokenBudget,
                onVisibleTextUpdated,
                ct,
                fastFailOnConnectionRefused);
        }

        private async Task<AskMoreStreamResult> SendStreamingChatCompletionAsync(
            AppSettings settings,
            object[] messages,
            double temperature,
            int maxTokens,
            Action<string>? onVisibleTextUpdated,
            CancellationToken ct,
            bool fastFailOnConnectionRefused = false)
        {
            return await SendChatCompletionCoreAsync(
                settings,
                messages,
                temperature,
                maxTokens,
                stream: true,
                "(Request cancelled)",
                async (response, token) => await ReadStreamingOrJsonResponseAsync(response, onVisibleTextUpdated, token),
                ct,
                fastFailOnConnectionRefused);
        }

        private async Task<AskMoreStreamResult> SendChatCompletionCoreAsync(
            AppSettings settings,
            object[] messages,
            double temperature,
            int maxTokens,
            bool stream,
            string cancelledMessage,
            Func<HttpResponseMessage, CancellationToken, Task<AskMoreStreamResult>> handleSuccessResponse,
            CancellationToken ct,
            bool fastFailOnConnectionRefused = false)
        {
            bool isLocalLlama = settings.IsKerkenezEngine ||
                                string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase);
            string serverLabel = settings.IsKerkenezEngine ? "Kerkenez Engine" : "llama-server";
            string endpointUrl = settings.GetEffectiveEndpointUrl();
            string modelName = settings.GetEffectiveModelName();
            string? apiKey = settings.GetEffectiveApiKey();

            var requestBody = new
            {
                model = modelName,
                messages,
                temperature,
                max_tokens = maxTokens,
                stream
            };

            string jsonPayload = JsonSerializer.Serialize(requestBody);

            const int maxRetries = 20; // Up to ~30-40s wait for large models to finish VRAM allocation
            for (int attempt = 0; attempt < maxRetries; attempt++)
            {
                if (ct.IsCancellationRequested)
                {
                    return new AskMoreStreamResult { Success = false, Content = cancelledMessage, WasStopped = true };
                }

                try
                {
                    using var request = new HttpRequestMessage(HttpMethod.Post, endpointUrl);
                    request.Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

                    if (!string.IsNullOrWhiteSpace(apiKey))
                    {
                        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
                    }

                    var completionOpt = stream ? HttpCompletionOption.ResponseHeadersRead : HttpCompletionOption.ResponseContentRead;
                    using var response = await HttpClient.SendAsync(request, completionOpt, ct);

                    if (response.IsSuccessStatusCode)
                    {
                        return await handleSuccessResponse(response, ct);
                    }
                    else
                    {
                        string errorText = await response.Content.ReadAsStringAsync(ct);

                        // If model is still loading into VRAM / RAM (HTTP 503 or "loading model"), pause and retry!
                        bool isModelLoading = (int)response.StatusCode == 503 ||
                                              errorText.Contains("loading model", StringComparison.OrdinalIgnoreCase) ||
                                              errorText.Contains("loading", StringComparison.OrdinalIgnoreCase);

                        if (isModelLoading && attempt < maxRetries - 1)
                        {
                            await Task.Delay(1500, ct);
                            continue;
                        }

                        string cleanError = ParseErrorMessage(errorText, response.StatusCode);
                        string msg = isLocalLlama
                            ? $"{serverLabel} returned an error: {cleanError}"
                            : $"AI service error: {cleanError}";
                        return new AskMoreStreamResult { Success = false, Content = msg };
                    }
                }
                catch (HttpRequestException ex)
                {
                    bool isConnectionRefused = IsConnectionRefusedException(ex);

                    if (fastFailOnConnectionRefused && isConnectionRefused)
                    {
                        return new AskMoreStreamResult
                        {
                            Success = false,
                            Content = $"Could not reach LLM endpoint ({endpointUrl}): {ex.Message}"
                        };
                    }

                    if (isLocalLlama)
                    {
                        bool isProcessRunning = false;
                        try
                        {
                            isProcessRunning = Process.GetProcessesByName("llama-server").Any(p => !p.HasExited);
                        }
                        catch { }

                        if (!isProcessRunning)
                        {
                            return new AskMoreStreamResult { Success = false, Content = $"{serverLabel} is not running or failed to start. Check Live Logs for details." };
                        }

                        if (attempt < maxRetries - 1 && isConnectionRefused)
                        {
                            await Task.Delay(1500, ct);
                            continue;
                        }

                        return new AskMoreStreamResult { Success = false, Content = $"{serverLabel} is not responding. Check Live Logs for details." };
                    }
                    else
                    {
                        if (attempt < maxRetries - 1 && isConnectionRefused)
                        {
                            await Task.Delay(1500, ct);
                            continue;
                        }

                        string backendTitle = string.Equals(settings.AiBackend, "Ollama", StringComparison.OrdinalIgnoreCase) ? "Ollama" : "Cloud AI";
                        return new AskMoreStreamResult { Success = false, Content = $"Could not connect to {backendTitle}. Ensure the service is running and accessible." };
                    }
                }
                catch (OperationCanceledException)
                {
                    return new AskMoreStreamResult { Success = false, Content = cancelledMessage, WasStopped = true };
                }
                catch (Exception ex)
                {
                    string msg = isLocalLlama
                        ? $"{serverLabel} error: {ex.Message}"
                        : $"Could not generate response: {ex.Message}";
                    return new AskMoreStreamResult { Success = false, Content = msg };
                }
            }

            string timeoutMsg = isLocalLlama
                ? $"{serverLabel} took too long to become ready. Check Live Logs for details."
                : "AI service took too long to respond. Please try again.";
            return new AskMoreStreamResult { Success = false, Content = timeoutMsg };
        }

        private static AskMoreStreamResult ParseNonStreamingResponse(string responseJson, string missingContentMessage)
        {
            using var doc = JsonDocument.Parse(responseJson);
            if (doc.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
            {
                var firstChoice = choices[0];
                if (firstChoice.TryGetProperty("message", out var msg))
                {
                    string contentText = msg.TryGetProperty("content", out var cp) && cp.ValueKind == JsonValueKind.String ? cp.GetString() ?? "" : "";
                    string reasoningText = msg.TryGetProperty("reasoning_content", out var rp) && rp.ValueKind == JsonValueKind.String ? rp.GetString() ?? "" : "";
                    if (string.IsNullOrWhiteSpace(reasoningText) && msg.TryGetProperty("reasoning", out var rp2) && rp2.ValueKind == JsonValueKind.String)
                    {
                        reasoningText = rp2.GetString() ?? "";
                    }

                    string rawOutput = !string.IsNullOrWhiteSpace(contentText) ? contentText.Trim() : reasoningText.Trim();
                    if (string.IsNullOrWhiteSpace(rawOutput))
                    {
                        return new AskMoreStreamResult { Success = false, Content = "(Empty response from LLM)" };
                    }

                    return new AskMoreStreamResult { Success = true, Content = rawOutput };
                }
            }

            return new AskMoreStreamResult { Success = false, Content = missingContentMessage };
        }

        private static async Task<AskMoreStreamResult> ReadStreamingOrJsonResponseAsync(
            HttpResponseMessage response,
            Action<string>? onVisibleTextUpdated,
            CancellationToken ct)
        {
            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            if (string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase))
            {
                string responseJson = await response.Content.ReadAsStringAsync(ct);
                var parsed = ParseNonStreamingResponse(responseJson, "(No answer content found in LLM response)");
                if (!parsed.Success) return parsed;

                string cleaned = StripThinkingTags(parsed.Content);
                if (string.IsNullOrWhiteSpace(cleaned))
                {
                    return new AskMoreStreamResult { Success = false, Content = "(Empty response from LLM)" };
                }

                onVisibleTextUpdated?.Invoke(cleaned);
                return new AskMoreStreamResult { Success = true, Content = cleaned };
            }

            var contentSb = new StringBuilder();
            var reasoningSb = new StringBuilder();
            string lastEmitted = string.Empty;

            using var cancelReg = ct.Register(() =>
            {
                try { response.Dispose(); } catch { }
            });

            try
            {
                using var stream = await response.Content.ReadAsStreamAsync(ct);
                using var reader = new StreamReader(stream, Encoding.UTF8);

                while (!ct.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(ct);
                    if (line == null) break;

                    if (string.IsNullOrWhiteSpace(line) || line.StartsWith(":", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                    {
                        // Handle servers that return plain JSON without application/json Content-Type
                        if (contentSb.Length == 0 && reasoningSb.Length == 0 && line.TrimStart().StartsWith("{", StringComparison.Ordinal))
                        {
                            string fullJson = line + await reader.ReadToEndAsync(ct);
                            var parsed = ParseNonStreamingResponse(fullJson, "(No answer content found in LLM response)");
                            if (!parsed.Success) return parsed;

                            string cleaned = StripThinkingTags(parsed.Content);
                            if (string.IsNullOrWhiteSpace(cleaned))
                            {
                                return new AskMoreStreamResult { Success = false, Content = "(Empty response from LLM)" };
                            }

                            onVisibleTextUpdated?.Invoke(cleaned);
                            return new AskMoreStreamResult { Success = true, Content = cleaned };
                        }
                        continue;
                    }

                    string data = line.Substring(5).Trim();
                    if (string.Equals(data, "[DONE]", StringComparison.OrdinalIgnoreCase))
                    {
                        break;
                    }

                    try
                    {
                        using var doc = JsonDocument.Parse(data);
                        if (!doc.RootElement.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
                        {
                            continue;
                        }

                        var firstChoice = choices[0];
                        string deltaContent = string.Empty;
                        string deltaReasoning = string.Empty;

                        if (firstChoice.TryGetProperty("delta", out var delta))
                        {
                            if (delta.TryGetProperty("content", out var cp) && cp.ValueKind == JsonValueKind.String)
                            {
                                deltaContent = cp.GetString() ?? string.Empty;
                            }
                            if (delta.TryGetProperty("reasoning_content", out var rp) && rp.ValueKind == JsonValueKind.String)
                            {
                                deltaReasoning = rp.GetString() ?? string.Empty;
                            }
                            else if (delta.TryGetProperty("reasoning", out var rp2) && rp2.ValueKind == JsonValueKind.String)
                            {
                                deltaReasoning = rp2.GetString() ?? string.Empty;
                            }
                        }
                        else if (firstChoice.TryGetProperty("message", out var msg))
                        {
                            if (msg.TryGetProperty("content", out var cp) && cp.ValueKind == JsonValueKind.String)
                            {
                                deltaContent = cp.GetString() ?? string.Empty;
                            }
                            if (msg.TryGetProperty("reasoning_content", out var rp) && rp.ValueKind == JsonValueKind.String)
                            {
                                deltaReasoning = rp.GetString() ?? string.Empty;
                            }
                        }

                        if (!string.IsNullOrEmpty(deltaReasoning))
                        {
                            reasoningSb.Append(deltaReasoning);
                        }

                        if (!string.IsNullOrEmpty(deltaContent))
                        {
                            contentSb.Append(deltaContent);
                            string visible = ExtractStreamingVisibleText(contentSb.ToString());
                            if (!string.IsNullOrEmpty(visible) && !string.Equals(visible, lastEmitted, StringComparison.Ordinal))
                            {
                                lastEmitted = visible;
                                onVisibleTextUpdated?.Invoke(visible);
                            }
                        }
                    }
                    catch
                    {
                        // Ignore malformed partial SSE frames
                    }
                }
            }
            catch (Exception) when (ct.IsCancellationRequested)
            {
                string partial = ExtractStreamingVisibleText(contentSb.ToString()).Trim();
                return new AskMoreStreamResult
                {
                    Success = !string.IsNullOrWhiteSpace(partial),
                    Content = partial,
                    WasStopped = true
                };
            }

            if (ct.IsCancellationRequested)
            {
                string partial = ExtractStreamingVisibleText(contentSb.ToString()).Trim();
                return new AskMoreStreamResult
                {
                    Success = !string.IsNullOrWhiteSpace(partial),
                    Content = partial,
                    WasStopped = true
                };
            }

            string rawFinal = contentSb.Length > 0 ? contentSb.ToString() : reasoningSb.ToString();
            string finalClean = StripThinkingTags(rawFinal);
            if (string.IsNullOrWhiteSpace(finalClean))
            {
                return new AskMoreStreamResult { Success = false, Content = "(Empty response from LLM)" };
            }

            return new AskMoreStreamResult { Success = true, Content = finalClean, WasStopped = false };
        }

        public static string ExtractStreamingVisibleText(string rawContent)
        {
            if (string.IsNullOrEmpty(rawContent)) return string.Empty;

            string text = rawContent;

            // Strip closed thinking/reasoning tags
            text = Regex.Replace(
                text,
                @"<(?:think|thought|reasoning|reflection)>.*?</(?:think|thought|reasoning|reflection)>",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            text = Regex.Replace(
                text,
                @"\[(?:THINK|THOUGHT|REASONING)\].*?\[\/(?:THINK|THOUGHT|REASONING)\]",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            text = Regex.Replace(
                text,
                @"^.*?</(?:think|thought|reasoning|reflection)>\s*",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);

            string trimmed = text.TrimStart();
            if (string.IsNullOrEmpty(trimmed)) return string.Empty;

            // Suppress unclosed reasoning blocks while streaming
            if (trimmed.StartsWith("<think", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<thought", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<reasoning", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("<reflection", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("[THINK", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("[THOUGHT", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("[REASONING", StringComparison.OrdinalIgnoreCase))
            {
                return string.Empty;
            }

            // Also suppress partial prefix of an opening tag on the very first token(s)
            if (trimmed.Length < 12)
            {
                string[] openingTags = { "<think>", "<thought>", "<reasoning>", "<reflection>", "[THINK]", "[THOUGHT]", "[REASONING]" };
                foreach (var tag in openingTags)
                {
                    if (tag.StartsWith(trimmed, StringComparison.OrdinalIgnoreCase))
                    {
                        return string.Empty;
                    }
                }
            }

            return trimmed;
        }

        public static string StripThinkingTags(string rawOutput)
        {
            if (string.IsNullOrWhiteSpace(rawOutput))
                return string.Empty;

            string text = rawOutput.Trim();

            text = Regex.Replace(
                text,
                @"<(?:think|thought|reasoning|reflection)>.*?</(?:think|thought|reasoning|reflection)>",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            ).Trim();

            text = Regex.Replace(
                text,
                @"\[(?:THINK|THOUGHT|REASONING)\].*?\[\/(?:THINK|THOUGHT|REASONING)\]",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            ).Trim();

            text = Regex.Replace(
                text,
                @"^.*?</(?:think|thought|reasoning|reflection)>\s*",
                "",
                RegexOptions.IgnoreCase | RegexOptions.Singleline
            ).Trim();

            if (text.StartsWith("<think>", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("<thought>", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("<reasoning>", StringComparison.OrdinalIgnoreCase) ||
                text.StartsWith("<reflection>", StringComparison.OrdinalIgnoreCase))
            {
                text = Regex.Replace(
                    text,
                    @"^<(?:think|thought|reasoning|reflection)>\s*",
                    "",
                    RegexOptions.IgnoreCase
                ).Trim();
            }

            return text;
        }

        private static string ParseErrorMessage(string json, System.Net.HttpStatusCode statusCode)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(json))
                {
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("error", out var errorProp))
                    {
                        if (errorProp.ValueKind == JsonValueKind.Object && errorProp.TryGetProperty("message", out var msgProp))
                        {
                            return msgProp.GetString() ?? errorProp.ToString();
                        }
                        if (errorProp.ValueKind == JsonValueKind.String)
                        {
                            return errorProp.GetString() ?? errorProp.ToString();
                        }
                        return errorProp.ToString();
                    }
                }
            }
            catch { }

            if (!string.IsNullOrWhiteSpace(json) && json.Length < 160 && !json.Contains("{") && !json.Contains("<html", StringComparison.OrdinalIgnoreCase))
            {
                return json.Trim();
            }

            return statusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized => "Invalid API key or unauthorized access.",
                System.Net.HttpStatusCode.NotFound => "Endpoint or model not found.",
                System.Net.HttpStatusCode.TooManyRequests => "Rate limit exceeded. Please wait a moment before trying again.",
                System.Net.HttpStatusCode.ServiceUnavailable => "Service is temporarily unavailable.",
                _ => $"Request failed with status {(int)statusCode} ({statusCode})."
            };
        }
    }

    public class RateLimitExceededException : Exception
    {
        public bool IsDailyQuotaExhausted { get; }
        public int RetryAfterSeconds { get; }

        public RateLimitExceededException(bool isDailyQuota, int retryAfterSeconds, string message)
            : base(message)
        {
            IsDailyQuotaExhausted = isDailyQuota;
            RetryAfterSeconds = Math.Max(5, retryAfterSeconds);
        }
    }
}
