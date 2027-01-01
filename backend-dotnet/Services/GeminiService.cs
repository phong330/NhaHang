using System.Net;
using System.Text;
using System.Text.Json;

namespace RestaurantApi.Services
{
    public class GeminiApiException : Exception
    {
        public string ErrorCode { get; }
        public HttpStatusCode? StatusCode { get; }

        public GeminiApiException(string errorCode, string message, HttpStatusCode? statusCode = null)
            : base(message)
        {
            ErrorCode = errorCode;
            StatusCode = statusCode;
        }
    }

    public class GeminiFunctionCall
    {
        public string Name { get; set; } = "";
        public JsonElement Args { get; set; }
    }

    public class GeminiTurnResult
    {
        public string? Text { get; set; }
        public List<GeminiFunctionCall> FunctionCalls { get; set; } = new();
        public JsonElement? RawModelContent { get; set; }
    }

    public class GeminiService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _config;
        private readonly ILogger<GeminiService> _logger;

        public GeminiService(
            IHttpClientFactory httpClientFactory,
            IConfiguration config,
            ILogger<GeminiService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _config = config;
            _logger = logger;
        }

        public string ChatModel => _config["Gemini:ChatModel"] ?? "gemini-3.5-flash-lite";
        public string EmbeddingModel => _config["Gemini:EmbeddingModel"] ?? "gemini-embedding-001";
        private string BaseUrl => (_config["Gemini:BaseUrl"] ?? "https://generativelanguage.googleapis.com/v1beta").TrimEnd('/');

        private string GetApiKey()
        {
            var key = _config["Gemini:ApiKey"];
            if (string.IsNullOrWhiteSpace(key))
                key = Environment.GetEnvironmentVariable("GEMINI_API_KEY");
            return key?.Trim() ?? "";
        }

        public bool IsConfigured()
        {
            var key = GetApiKey();
            return !string.IsNullOrWhiteSpace(key) && !key.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase);
        }

        public async Task<float[]> CreateEmbeddingAsync(string text, CancellationToken ct = default)
        {
            var apiKey = GetApiKey();
            if (!IsConfigured())
            {
                throw new GeminiApiException(
                    "MISSING_API_KEY",
                    "Chưa cấu hình Gemini API Key ở Backend (User Secrets hoặc biến môi trường GEMINI_API_KEY).",
                    HttpStatusCode.ServiceUnavailable);
            }

            var modelsToTry = new[] { EmbeddingModel, "text-embedding-004" }.Distinct().ToArray();
            Exception? lastError = null;

            foreach (var model in modelsToTry)
            {
                try
                {
                    var url = $"{BaseUrl}/models/{model}:embedContent";
                    var payload = new
                    {
                        content = new
                        {
                            parts = new[] { new { text } }
                        }
                    };

                    var client = _httpClientFactory.CreateClient("GeminiClient");
                    using var req = new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
                    };
                    req.Headers.Add("x-goog-api-key", apiKey);

                    using var res = await client.SendAsync(req, ct);
                    var body = await res.Content.ReadAsStringAsync(ct);

                    if (res.StatusCode == HttpStatusCode.NotFound && model != modelsToTry.Last())
                    {
                        continue;
                    }

                    if (!res.IsSuccessStatusCode)
                    {
                        ThrowFriendlyGeminiError(res.StatusCode, body, "embedding");
                    }

                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("embedding", out var embEl) &&
                        embEl.TryGetProperty("values", out var valuesEl) &&
                        valuesEl.ValueKind == JsonValueKind.Array)
                    {
                        var vector = new float[valuesEl.GetArrayLength()];
                        int i = 0;
                        foreach (var v in valuesEl.EnumerateArray())
                        {
                            vector[i++] = v.GetSingle();
                        }
                        return vector;
                    }

                    throw new GeminiApiException("EMBEDDING_PARSE_ERROR", "Không đọc được vector embedding từ Gemini API.");
                }
                catch (GeminiApiException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    _logger.LogWarning(ex, "Lỗi gọi Gemini Embedding với model {Model}", model);
                }
            }

            throw new GeminiApiException("UPSTREAM_ERROR", $"Không thể tạo embedding từ Gemini API: {lastError?.Message}");
        }

        /// <summary>
        /// Gửi 1 lượt hội thoại có kèm khai báo Function Calling (tools).
        /// </summary>
        public async Task<GeminiTurnResult> GenerateTurnWithToolsAsync(
            string systemInstruction,
            List<object> contents,
            object[]? tools,
            CancellationToken ct = default)
        {
            var apiKey = GetApiKey();
            if (!IsConfigured())
            {
                throw new GeminiApiException(
                    "MISSING_API_KEY",
                    "Trợ lý AI chưa được cấu hình Gemini API Key trên máy chủ. Vui lòng thiết lập User Secrets (Gemini:ApiKey) hoặc biến môi trường GEMINI_API_KEY.",
                    HttpStatusCode.ServiceUnavailable);
            }

            var url = $"{BaseUrl}/models/{ChatModel}:generateContent";

            var payloadDict = new Dictionary<string, object>
            {
                ["system_instruction"] = new
                {
                    parts = new[] { new { text = systemInstruction } }
                },
                ["contents"] = contents,
                ["generationConfig"] = new
                {
                    temperature = 0.55,
                    topP = 0.92,
                    maxOutputTokens = 950
                }
            };

            if (tools != null && tools.Length > 0)
            {
                payloadDict["tools"] = tools;
            }

            try
            {
                var client = _httpClientFactory.CreateClient("GeminiClient");
                var jsonPayload = JsonSerializer.Serialize(payloadDict);

                for (int attempt = 0; attempt < 2; attempt++)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                    };
                    req.Headers.Add("x-goog-api-key", apiKey);

                    using var res = await client.SendAsync(req, ct);
                    var body = await res.Content.ReadAsStringAsync(ct);

                    if (res.StatusCode == HttpStatusCode.ServiceUnavailable && attempt == 0)
                    {
                        _logger.LogWarning("Gemini 503 tạm thời quá tải, tự động thử lại lần 2...");
                        await Task.Delay(800, ct);
                        continue;
                    }

                    if (!res.IsSuccessStatusCode)
                    {
                        ThrowFriendlyGeminiError(res.StatusCode, body, "chat");
                    }

                    return ParseTurnResponse(body);
                }

                throw new GeminiApiException("UPSTREAM_ERROR", "Dịch vụ AI đang quá tải tạm thời. Vui lòng thử lại sau giây lát.", HttpStatusCode.ServiceUnavailable);
            }
            catch (TaskCanceledException)
            {
                throw new GeminiApiException("TIMEOUT", "Kết nối tới Gemini API bị quá thời gian chờ. Vui lòng thử lại sau giây lát.", HttpStatusCode.GatewayTimeout);
            }
            catch (GeminiApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi gọi Gemini GenerateContent");
                throw new GeminiApiException("UPSTREAM_ERROR", "Không thể kết nối tới dịch vụ AI lúc này. Vui lòng thử lại sau.", HttpStatusCode.BadGateway);
            }
        }

        /// <summary>
        /// Gọi Gemini streamGenerateContent?alt=sse để phát câu trả lời dạng streaming theo thời gian thực.
        /// </summary>
        public async Task<string> StreamGenerateChatAsync(
            string systemInstruction,
            List<object> contents,
            Func<string, Task> onChunk,
            CancellationToken ct = default)
        {
            var apiKey = GetApiKey();
            if (!IsConfigured())
            {
                throw new GeminiApiException(
                    "MISSING_API_KEY",
                    "Trợ lý AI chưa được cấu hình Gemini API Key trên máy chủ.",
                    HttpStatusCode.ServiceUnavailable);
            }

            var url = $"{BaseUrl}/models/{ChatModel}:streamGenerateContent?alt=sse";
            var payload = new
            {
                system_instruction = new
                {
                    parts = new[] { new { text = systemInstruction } }
                },
                contents,
                generationConfig = new
                {
                    temperature = 0.55,
                    topP = 0.92,
                    maxOutputTokens = 950
                }
            };

            try
            {
                var client = _httpClientFactory.CreateClient("GeminiClient");
                var jsonPayload = JsonSerializer.Serialize(payload);

                HttpResponseMessage? res = null;
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    using var req = new HttpRequestMessage(HttpMethod.Post, url)
                    {
                        Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                    };
                    req.Headers.Add("x-goog-api-key", apiKey);

                    res = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                    if (res.StatusCode == HttpStatusCode.ServiceUnavailable && attempt == 0)
                    {
                        _logger.LogWarning("Gemini stream 503 tạm thời quá tải, tự động thử lại lần 2...");
                        res.Dispose();
                        res = null;
                        await Task.Delay(800, ct);
                        continue;
                    }
                    break;
                }

                using var finalRes = res!;
                if (!finalRes.IsSuccessStatusCode)
                {
                    var errBody = await finalRes.Content.ReadAsStringAsync(ct);
                    ThrowFriendlyGeminiError(finalRes.StatusCode, errBody, "stream");
                }

                var fullText = new StringBuilder();
                using var stream = await finalRes.Content.ReadAsStreamAsync(ct);
                using var reader = new StreamReader(stream, Encoding.UTF8);

                while (!reader.EndOfStream && !ct.IsCancellationRequested)
                {
                    var line = await reader.ReadLineAsync(ct);
                    if (string.IsNullOrWhiteSpace(line) || !line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var jsonPart = line["data:".Length..].Trim();
                    if (string.IsNullOrEmpty(jsonPart) || jsonPart == "[DONE]")
                        continue;

                    try
                    {
                        using var doc = JsonDocument.Parse(jsonPart);
                        if (doc.RootElement.TryGetProperty("candidates", out var candidates) &&
                            candidates.ValueKind == JsonValueKind.Array &&
                            candidates.GetArrayLength() > 0)
                        {
                            var first = candidates[0];
                            if (first.TryGetProperty("content", out var content) &&
                                content.TryGetProperty("parts", out var parts) &&
                                parts.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var part in parts.EnumerateArray())
                                {
                                    if (part.TryGetProperty("text", out var textEl))
                                    {
                                        var delta = textEl.GetString();
                                        if (!string.IsNullOrEmpty(delta))
                                        {
                                            fullText.Append(delta);
                                            await onChunk(delta);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    catch (JsonException)
                    {
                        // Bỏ qua chunk không hoàn chỉnh nếu có
                    }
                }

                return fullText.ToString().Trim();
            }
            catch (TaskCanceledException)
            {
                throw new GeminiApiException("TIMEOUT", "Kết nối tới Gemini API bị quá thời gian chờ. Vui lòng thử lại sau giây lát.", HttpStatusCode.GatewayTimeout);
            }
            catch (GeminiApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi gọi Gemini StreamGenerateContent");
                throw new GeminiApiException("UPSTREAM_ERROR", "Không thể kết nối tới dịch vụ AI lúc này. Vui lòng thử lại sau.", HttpStatusCode.BadGateway);
            }
        }

        private static GeminiTurnResult ParseTurnResponse(string body)
        {
            var result = new GeminiTurnResult();

            using var doc = JsonDocument.Parse(body);
            if (!doc.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
            {
                throw new GeminiApiException("EMPTY_RESPONSE", "Trợ lý AI chưa thể tạo câu trả lời lúc này. Bạn vui lòng thử hỏi lại nhé.");
            }

            var first = candidates[0];
            if (first.TryGetProperty("content", out var content))
            {
                result.RawModelContent = content.Clone();

                if (content.TryGetProperty("parts", out var parts) && parts.ValueKind == JsonValueKind.Array)
                {
                    var textSb = new StringBuilder();
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("functionCall", out var fnCall))
                        {
                            var fnName = fnCall.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? "" : "";
                            JsonElement fnArgs = fnCall.TryGetProperty("args", out var aEl)
                                ? aEl.Clone()
                                : JsonDocument.Parse("{}").RootElement.Clone();

                            if (!string.IsNullOrWhiteSpace(fnName))
                            {
                                result.FunctionCalls.Add(new GeminiFunctionCall
                                {
                                    Name = fnName,
                                    Args = fnArgs
                                });
                            }
                        }
                        else if (part.TryGetProperty("text", out var textEl))
                        {
                            textSb.Append(textEl.GetString());
                        }
                    }

                    var text = textSb.ToString().Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        result.Text = text;
                    }
                }
            }

            return result;
        }

        private void ThrowFriendlyGeminiError(HttpStatusCode statusCode, string responseBody, string operation)
        {
            _logger.LogWarning("Gemini {Operation} error {Status}: {Body}", operation, (int)statusCode, responseBody.Length > 400 ? responseBody[..400] : responseBody);

            if (statusCode == HttpStatusCode.TooManyRequests ||
                responseBody.Contains("RESOURCE_EXHAUSTED", StringComparison.OrdinalIgnoreCase) ||
                responseBody.Contains("quota", StringComparison.OrdinalIgnoreCase))
            {
                throw new GeminiApiException(
                    "QUOTA_EXCEEDED",
                    "Trợ lý AI hiện đã hết hạn mức truy cập tạm thời (Gemini API quota). Vui lòng thử lại sau ít phút hoặc liên hệ hotline 0256 3823 4567 để được hỗ trợ ngay.",
                    HttpStatusCode.TooManyRequests);
            }

            if (statusCode == HttpStatusCode.Unauthorized || statusCode == HttpStatusCode.Forbidden ||
                responseBody.Contains("API_KEY_INVALID", StringComparison.OrdinalIgnoreCase))
            {
                throw new GeminiApiException(
                    "INVALID_API_KEY",
                    "Gemini API Key trên máy chủ không hợp lệ hoặc chưa được cấp quyền. Vui lòng kiểm tra lại cấu hình Backend.",
                    HttpStatusCode.ServiceUnavailable);
            }

            throw new GeminiApiException(
                "UPSTREAM_ERROR",
                "Dịch vụ AI đang tạm bận. Bạn vui lòng thử lại sau giây lát nhé.",
                statusCode);
        }
    }
}
