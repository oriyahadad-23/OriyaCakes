using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OriyaCakes.Services
{
    // קובץ זה מחבר את צד השרת ל-Groq API באמצעות HttpClient, שולח את נתוני הקטלוג מהמסד ומפענח תשובת JSON מובנית עם מזהי מוצר לאימות
    public class ExternalAiShoppingService : IAiShoppingService
    {
        private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
        };

        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<ExternalAiShoppingService> _logger;

        public ExternalAiShoppingService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<ExternalAiShoppingService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<AiProviderResult> AskAsync(
            string question,
            IReadOnlyList<AiCatalogProductSnapshot> catalogProducts,
            CancellationToken cancellationToken = default)
        {
            var simulateFailure = _configuration.GetValue<bool>("AiAssistant:SimulateFailure");
            if (simulateFailure)
            {
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "שירות ה-AI מדמה תקלה כרגע (SimulateFailure). החנות ממשיכה לפעול כרגיל."
                };
            }

            var apiKey = _configuration["AiAssistant:ApiKey"]?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = false,
                    ErrorMessage = "מפתח ה-API של עוזר ה-AI אינו מוגדר בצד השרת (User Secrets)."
                };
            }

            var baseUrl = (_configuration["AiAssistant:BaseUrl"] ?? "https://api.groq.com/openai/v1/").Trim();
            var model = (_configuration["AiAssistant:Model"] ?? "openai/gpt-oss-120b").Trim();
            var timeoutSeconds = _configuration.GetValue<int?>("AiAssistant:TimeoutSeconds") ?? 30;

            var fullEndpoint = $"{baseUrl.TrimEnd('/')}/chat/completions";
            if (!Uri.TryCreate(fullEndpoint, UriKind.Absolute, out var endpointUri) ||
                (endpointUri.Scheme != Uri.UriSchemeHttp && endpointUri.Scheme != Uri.UriSchemeHttps))
            {
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "כתובת ה-API של עוזר ה-AI אינה תקינה. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל."
                };
            }

            var systemPrompt =
                "את עוזרת קניות אישית ומקצועית של קונדיטוריית OriyaCakes. עני בעברית ברורה, אדיבה ומדויקת.\n" +
                "כללי חובה:\n" +
                "1. הסתמכי אך ורק על רשימת המוצרים שסופקה לך מהמסד. לעולם אל תמציאי מוצרים, מחירים, מלאי, מידות או מפרטים.\n" +
                "2. בהמלצת מוצרים לפי חיפוש, תקציב או מאפיינים: החזירי במערך recommendedProductIds לכל היותר 3 מזהי מוצרים (id) שבהם מלאי > 0 בלבד.\n" +
                "3. לעולם אל תמליצי על מוצר שסותר דרישה מפורשת (אם ביקשו פרווה אל תמליצי על חלבי; אם ביקשו ללא גלוטן אל תמליצי על מוצר שבו כתוב ללא גלוטן: לא; אם ביקשו תקציב מקסימלי בדקי לפי המחיר הנוכחי; אם ביקשו במבצע בדקי שמופיע במבצע).\n" +
                "4. אם אין מוצר זמין במלאי שמתאים לדרישות, החזירי recommendedProductIds ריק ([]) והסבירי ב-answer שלא נמצאו מוצרים מתאימים.\n" +
                "5. בהשוואה או שאלת מחיר/מלאי/מפרט: צייני רק נתונים מהרשימה. אם נשאל פרט שאינו מופיע במפרט או בתיאור, אמרי שהפרט אינו זמין במפרט.\n" +
                "6. אינך יכולה לשנות מחירים, מלאי, הזמנות או תשלומים.";

            var catalogText = BuildCompactCatalogText(catalogProducts);

            var userPrompt =
                $"קטלוג המוצרים העדכני מהמסד:\n{catalogText}\n\n" +
                $"שאלת הלקוח:\n{question}";

            var payload = new
            {
                model,
                temperature = 0.2,
                reasoning_effort = "low",
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = userPrompt }
                },
                response_format = new
                {
                    type = "json_schema",
                    json_schema = new
                    {
                        name = "oriya_cakes_recommendation",
                        strict = true,
                        schema = new
                        {
                            type = "object",
                            properties = new
                            {
                                answer = new { type = "string" },
                                recommendedProductIds = new
                                {
                                    type = "array",
                                    items = new { type = "integer" }
                                }
                            },
                            required = new[] { "answer", "recommendedProductIds" },
                            additionalProperties = false
                        }
                    }
                }
            };

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(timeoutSeconds, 3, 60)));

            try
            {
                using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpointUri)
                {
                    Content = new StringContent(JsonSerializer.Serialize(payload, JsonOptions), Encoding.UTF8, "application/json")
                };
                httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

                using var response = await _httpClient.SendAsync(httpRequest, timeoutCts.Token);
                var responseBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);

                if (!response.IsSuccessStatusCode)
                {
                    var providerError = TryExtractProviderErrorMessage(responseBody);
                    _logger.LogWarning("AI provider returned status {StatusCode}: {Error}", (int)response.StatusCode, providerError ?? "Unknown");

                    var message = response.StatusCode switch
                    {
                        HttpStatusCode.TooManyRequests => "הגעת למגבלת הבקשות הזמנית של שירות ה-AI החינמי. נסי שוב בעוד כדקה.",
                        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "מפתח ה-API של שירות ה-AI נדחה. יש לבדוק את ההגדרה ב-User Secrets.",
                        _ => string.IsNullOrWhiteSpace(providerError)
                            ? $"שירות ה-AI החזיר שגיאה זמנית (קוד {(int)response.StatusCode}). החנות ממשיכה לפעול כרגיל."
                            : $"שירות ה-AI החזיר שגיאה ({(int)response.StatusCode}): {providerError}"
                    };

                    return new AiProviderResult
                    {
                        Success = false,
                        IsConfigured = true,
                        ErrorMessage = message
                    };
                }

                var chatResponse = JsonSerializer.Deserialize<ChatCompletionsResponse>(responseBody, JsonOptions);
                var rawText = chatResponse?.Choices?.FirstOrDefault()?.Message?.Content;

                if (string.IsNullOrWhiteSpace(rawText))
                {
                    return new AiProviderResult
                    {
                        Success = false,
                        IsConfigured = true,
                        ErrorMessage = "לא התקבלה תשובה תקינה משירות ה-AI. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל."
                    };
                }

                var structured = TryParseStructuredAnswer(rawText);
                if (structured == null || string.IsNullOrWhiteSpace(structured.Answer))
                {
                    return new AiProviderResult
                    {
                        Success = false,
                        IsConfigured = true,
                        ErrorMessage = "תשובת שירות ה-AI לא הייתה בפורמט צפוי. ניתן להמשיך לגלוש ולרכוש כרגיל."
                    };
                }

                return new AiProviderResult
                {
                    Success = true,
                    IsConfigured = true,
                    ReplyText = structured.Answer.Trim(),
                    RecommendedProductIds = (structured.RecommendedProductIds ?? new List<int>())
                        .Where(id => id > 0)
                        .Distinct()
                        .Take(3)
                        .ToList()
                };
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("AI provider request timed out after {TimeoutSeconds}s.", timeoutSeconds);
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "הבקשה לשירות ה-AI ארכה זמן רב מדי (Timeout). החנות ממשיכה לפעול כרגיל."
                };
            }
            catch (HttpRequestException ex)
            {
                _logger.LogWarning(ex, "Network error while calling AI provider.");
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "שגיאת תקשורת מול שירות ה-AI החיצוני. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל."
                };
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Failed to parse AI provider JSON response.");
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "שגיאה בפענוח תשובת שירות ה-AI. החנות ממשיכה לפעול כרגיל."
                };
            }
            catch (Exception ex) when (ex is FormatException || ex is NotSupportedException || ex is InvalidOperationException)
            {
                _logger.LogWarning(ex, "Invalid request configuration while calling AI provider.");
                return new AiProviderResult
                {
                    Success = false,
                    IsConfigured = true,
                    ErrorMessage = "תקלה בהגדרת הפנייה לשירות ה-AI החיצוני. ניתן להמשיך לגלוש ולרכוש בחנות כרגיל."
                };
            }
        }

        private static string BuildCompactCatalogText(IReadOnlyList<AiCatalogProductSnapshot> catalogProducts)
        {
            var sb = new StringBuilder();
            foreach (var p in catalogProducts)
            {
                var saleText = p.HasActiveDiscount
                    ? $" (מחיר רגיל:{p.Price:0.##}₪, במבצע)"
                    : string.Empty;
                var specs = p.Specifications
                    .Replace("\r\n", "; ", StringComparison.Ordinal)
                    .Replace("\n", "; ", StringComparison.Ordinal)
                    .Trim();
                var desc = TruncateText(p.Description, 90);

                sb.AppendLine($"id={p.Id} | {p.Name} | קטגוריה:{p.CategoryName} | מחיר:{p.EffectivePrice:0.##}₪{saleText} | מלאי:{p.StockQuantity} | מפרט:{specs} | תיאור:{desc}");
            }

            return sb.ToString().TrimEnd();
        }

        private static string TruncateText(string? value, int maxLength)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return string.Empty;
            }

            var singleLine = value
                .Replace("\r\n", " ", StringComparison.Ordinal)
                .Replace("\n", " ", StringComparison.Ordinal)
                .Trim();

            return singleLine.Length <= maxLength
                ? singleLine
                : singleLine.Substring(0, maxLength - 3) + "...";
        }

        private static AiStructuredAnswer? TryParseStructuredAnswer(string rawText)
        {
            var cleaned = rawText.Trim();
            if (cleaned.StartsWith("```", StringComparison.Ordinal))
            {
                var firstNewLine = cleaned.IndexOf('\n');
                var lastFence = cleaned.LastIndexOf("```", StringComparison.Ordinal);
                if (firstNewLine >= 0 && lastFence > firstNewLine)
                {
                    cleaned = cleaned.Substring(firstNewLine + 1, lastFence - firstNewLine - 1).Trim();
                }
            }

            return JsonSerializer.Deserialize<AiStructuredAnswer>(cleaned, JsonOptions);
        }

        private static string? TryExtractProviderErrorMessage(string responseBody)
        {
            if (string.IsNullOrWhiteSpace(responseBody))
            {
                return null;
            }

            try
            {
                using var doc = JsonDocument.Parse(responseBody);
                if (doc.RootElement.TryGetProperty("error", out var errorElement) &&
                    errorElement.TryGetProperty("message", out var messageElement) &&
                    messageElement.ValueKind == JsonValueKind.String)
                {
                    return messageElement.GetString();
                }
            }
            catch (JsonException)
            {
                // התעלמות משגיאת פענוח במקרה שהספק החזיר גוף שאינו JSON
            }

            return null;
        }

        private class ChatCompletionsResponse
        {
            [JsonPropertyName("choices")]
            public List<ChatChoice>? Choices { get; set; }
        }

        private class ChatChoice
        {
            [JsonPropertyName("message")]
            public ChatMessage? Message { get; set; }
        }

        private class ChatMessage
        {
            [JsonPropertyName("content")]
            public string? Content { get; set; }
        }

        private class AiStructuredAnswer
        {
            [JsonPropertyName("answer")]
            public string? Answer { get; set; }

            [JsonPropertyName("recommendedProductIds")]
            public List<int>? RecommendedProductIds { get; set; }
        }
    }
}
