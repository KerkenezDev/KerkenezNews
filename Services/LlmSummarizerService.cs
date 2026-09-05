using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using KerkenezNews.Models;

namespace KerkenezNews.Services
{
    public class LlmSummarizerService
    {
        private static readonly HttpClient HttpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };

        public static string PrepareArticleBodyForSummary(string fullBody, int maxChars)
        {
            if (string.IsNullOrWhiteSpace(fullBody))
                return "(No text content in this article)";

            if (maxChars <= 0 || fullBody.Length <= maxChars)
                return fullBody;

            return fullBody.Substring(0, maxChars) + "\r\n\r\n... [Remaining article content truncated for AI context length limit]";
        }

        public async Task<string> SummarizeArticleAsync(
            NewsArticle article,
            AppSettings settings,
            CancellationToken ct = default)
        {
            if (settings.IsAiDisabled)
            {
                return string.Empty;
            }

            bool isLlama = string.Equals(settings.AiBackend, "LlamaCpp", StringComparison.OrdinalIgnoreCase);
            if (isLlama)
            {
                if (string.IsNullOrWhiteSpace(settings.LlamaModelPath))
                {
                    return "No GGUF model selected. Go to Settings > AI Backend to select a model.";
                }

                if (!File.Exists(settings.LlamaModelPath))
                {
                    string fileName = Path.GetFileName(settings.LlamaModelPath);
                    return string.IsNullOrWhiteSpace(fileName)
                        ? "Model file not found. Please verify the GGUF model path in Settings."
                        : $"Model file not found ({fileName}). Please verify the GGUF model path in Settings.";
                }
            }

            string articleContentForLlm = PrepareArticleBodyForSummary(article.ContentClean, settings.MaxSummaryArticleChars);

            var userContent = $"Headline: {article.Title}\r\n" +
                              $"Source: {article.FeedName}\r\n" +
                              $"Published: {article.PublishedUtc:yyyy-MM-dd HH:mm UTC}\r\n" +
                              $"Article Content:\r\n{articleContentForLlm}\r\n\r\n" +
                              $"Summarize the article above in 2-3 concise bullet points highlighting key facts, figures, and developments, followed by 1 sentence explaining the strategic impact or broader context.\r\n" +
                              $"Do NOT prepend 'Summary:' or write any headers, greetings, or scratchpad commentary. Start immediately with the first bullet point:\r\n" +
                              $"• <Takeaway 1>\r\n" +
                              $"• <Takeaway 2>\r\n\r\n" +
                              $"Impact: <Strategic context>";

            string endpointUrl = settings.GetEffectiveEndpointUrl();
            string modelName = settings.GetEffectiveModelName();
            string? apiKey = settings.GetEffectiveApiKey();

            string systemPrompt = settings.SystemPrompt;
            int tokenBudget = settings.MaxTokens > 0 ? settings.MaxTokens : 350;

            var requestBody = new
            {
                model = modelName,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userContent }
                },
                temperature = settings.Temperature,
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

                    if (attempt < maxRetries - 1)
                    {
                        await Task.Delay(1500, ct);
                    }
                }
                catch (Exception ex)
                {
                    if (attempt == maxRetries - 1 || ct.IsCancellationRequested)
                    {
                        return $"(Could not reach LLM backend: {ex.Message})";
                    }
                    await Task.Delay(1500, ct);
                }
            }

            return "(LLM timed out or failed to respond)";
        }

        public static string CleanLlmSummary(string rawLlmOutput)
        {
            if (string.IsNullOrWhiteSpace(rawLlmOutput)) return "(No summary)";

            string text = rawLlmOutput.Trim();

            // 1. Remove any Priority line
            text = Regex.Replace(text, @"(?im)^\s*Priority:\s*[1-3]\s*$", "");
            text = Regex.Replace(text, @"(?i)Priority:\s*[1-3]\s*", "");

            // 2. Remove leading "Summary:" or "**Summary:**" or "### Summary" headers
            text = Regex.Replace(text, @"^(?i)(?:\*{1,2}|#{1,4}\s*)?summary\s*:?(?:\*{1,2})?\s*[\r\n]*", "");
            text = Regex.Replace(text, @"^(?i)executive summary\s*:?\s*[\r\n]*", "");
            text = Regex.Replace(text, @"^(?i)key takeaways\s*:?\s*[\r\n]*", "");

            // 3. Ensure clean line breaks between squashed bullets: e.g. "site.• The incident" -> "site.\r\n• The incident"
            text = Regex.Replace(text, @"(?<=[^\r\n])\s*•\s*", "\r\n• ");

            // 4. Ensure clean line breaks before "Impact:": e.g. "misalignments.Impact: This" -> "misalignments.\r\n\r\nImpact: This"
            text = Regex.Replace(text, @"(?<=[^\r\n])\s*(Impact:\s*)", "\r\n\r\n$1", RegexOptions.IgnoreCase);

            // 5. Remove any leftover trailing or duplicate empty lines
            text = Regex.Replace(text, @"\r?\n{3,}", "\r\n\r\n");

            return text.Trim();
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
    }
}
