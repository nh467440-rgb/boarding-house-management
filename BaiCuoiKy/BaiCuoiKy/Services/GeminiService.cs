using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace BaiCuoiKy.Services
{
    public class GeminiService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _model;

        public GeminiService(
            HttpClient httpClient,
            IConfiguration configuration)
        {
            _httpClient = httpClient;

            _apiKey =
                configuration["GeminiSettings:ApiKey"]
                ?? configuration["AiSettings:ApiKey"]
                ?? string.Empty;

            _model =
                configuration["GeminiSettings:Model"]
                ?? configuration["AiSettings:Model"]
                ?? "gemini-1.5-flash";
        }

        public async Task<string> GenerateReplyAsync(
            List<(string Sender, string Content)> history,
            string systemInstruction = "")
        {
            // 1. Kiểm tra API Key.
            if (string.IsNullOrWhiteSpace(_apiKey))
            {
                throw new InvalidOperationException(
                    "Chưa cấu hình Gemini API Key trong appsettings.json (AiSettings:ApiKey).");
            }

            // 2. Chuyển đổi lịch sử hội thoại.
            var contents = new List<object>();

            if (history != null)
            {
                foreach (var item in history)
                {
                    if (string.IsNullOrWhiteSpace(item.Content))
                    {
                        continue;
                    }

                    var role = string.Equals(
                        item.Sender,
                        "user",
                        StringComparison.OrdinalIgnoreCase)
                        ? "user"
                        : "model";

                    contents.Add(new
                    {
                        role = role,
                        parts = new[]
                        {
                            new { text = item.Content }
                        }
                    });
                }
            }

            // 3. Nếu chưa có lịch sử, tạo nội dung mặc định.
            if (contents.Count == 0)
            {
                contents.Add(new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = "Xin chào" }
                    }
                });
            }

            // 4. Tạo Request Body có system_instruction.
            var requestBody = new
            {
                contents = contents,

                system_instruction = string.IsNullOrWhiteSpace(systemInstruction)
                    ? null
                    : new
                    {
                        parts = new[]
                        {
                            new { text = systemInstruction }
                        }
                    },

                generationConfig = new
                {
                    temperature = 0.7,
                    maxOutputTokens = 2048
                }
            };

            var jsonBody = JsonSerializer.Serialize(
                requestBody,
                new JsonSerializerOptions
                {
                    DefaultIgnoreCondition =
                        System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
                });

            // 5. Danh sách các model fallback để thử nếu model chỉ định gặp 404
            var modelsToTry = new List<string>();
            if (!string.IsNullOrWhiteSpace(_model)) modelsToTry.Add(_model);
            if (!modelsToTry.Contains("gemini-2.0-flash")) modelsToTry.Add("gemini-2.0-flash");
            if (!modelsToTry.Contains("gemini-1.5-flash-latest")) modelsToTry.Add("gemini-1.5-flash-latest");
            if (!modelsToTry.Contains("gemini-1.5-flash")) modelsToTry.Add("gemini-1.5-flash");

            string lastErrorMessage = string.Empty;

            foreach (var currentModel in modelsToTry)
            {
                var apiUrl = $"https://generativelanguage.googleapis.com/v1beta/models/{currentModel}:generateContent?key={_apiKey}";

                using var request = new HttpRequestMessage(HttpMethod.Post, apiUrl);
                request.Headers.TryAddWithoutValidation("x-goog-api-key", _apiKey);
                request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");

                using var response = await _httpClient.SendAsync(request);
                var responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    // Đọc thành công nội dung trả lời từ Gemini
                    return ParseReply(responseString);
                }

                var statusCode = (int)response.StatusCode;
                string apiError = ExtractApiErrorMessage(responseString);

                // Nếu 404 (model không tìm thấy), thử model tiếp theo trong danh sách
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    lastErrorMessage = $"Google Gemini API trả về mã lỗi 404 (Không tìm thấy model hoặc API Key không hợp lệ).";
                    continue;
                }

                // Nếu là lỗi khác (401, 403, 429...) thì ném lỗi ngay mà không cần thử model khác
                if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                {
                    throw new HttpRequestException(
                        "Gemini từ chối xác thực API Key (Mã 401/403). API Key hiện tại không hợp lệ hoặc đã hết hạn. Hãy cập nhật API Key chuẩn từ Google AI Studio (bắt đầu bằng 'AIzaSy...') vào appsettings.json.");
                }

                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    throw new HttpRequestException(
                        "Gemini đã đạt giới hạn hạn mức yêu cầu (Mã 429 - Quota Exceeded). Vui lòng thử lại sau.");
                }

                throw new HttpRequestException($"Gemini API lỗi ({statusCode}): {apiError}");
            }

            // Nếu tất cả các model đều trả về 404
            throw new HttpRequestException(
                "Google Gemini API trả về lỗi 404. Nguyên nhân do API Key trong appsettings.json không phải là khóa Google AI Studio hợp lệ (khóa chuẩn cần bắt đầu bằng 'AIzaSy...'). Vui lòng tạo key tại https://aistudio.google.com/ và dán vào appsettings.json.");
        }

        private static string ExtractApiErrorMessage(string responseString)
        {
            try
            {
                using var errorDoc = JsonDocument.Parse(responseString);
                if (errorDoc.RootElement.TryGetProperty("error", out var errorElement)
                    && errorElement.TryGetProperty("message", out var messageElement))
                {
                    return messageElement.GetString() ?? string.Empty;
                }
            }
            catch (JsonException)
            {
            }
            return string.Empty;
        }

        private static string ParseReply(string responseString)
        {
            using var doc = JsonDocument.Parse(responseString);
            var root = doc.RootElement;

            if (!root.TryGetProperty("candidates", out var candidates)
                || candidates.ValueKind != JsonValueKind.Array
                || candidates.GetArrayLength() == 0)
            {
                if (root.TryGetProperty("promptFeedback", out var feedback))
                {
                    throw new InvalidOperationException("Gemini từ chối trả lời: " + feedback);
                }
                throw new InvalidOperationException("Gemini không trả về kết quả hợp lệ.");
            }

            var candidate = candidates[0];
            if (!candidate.TryGetProperty("content", out var content)
                || !content.TryGetProperty("parts", out var parts)
                || parts.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidOperationException("Phản hồi Gemini không có cấu trúc nội dung hợp lệ.");
            }

            var replyBuilder = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (part.TryGetProperty("text", out var textElement))
                {
                    var text = textElement.GetString();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        if (replyBuilder.Length > 0)
                        {
                            replyBuilder.AppendLine();
                        }
                        replyBuilder.Append(text);
                    }
                }
            }

            var reply = replyBuilder.ToString().Trim();
            if (string.IsNullOrWhiteSpace(reply))
            {
                throw new InvalidOperationException("Gemini đã phản hồi nhưng không có nội dung văn bản.");
            }

            return reply;
        }
    }
}
