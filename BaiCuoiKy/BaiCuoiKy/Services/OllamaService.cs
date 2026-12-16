using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;

namespace BaiCuoiKy.Services
{
    public class OllamaService
    {
        private readonly HttpClient _httpClient;
        private readonly string _endpoint;
        private readonly string _model;

        public OllamaService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            // Tăng thời gian chờ (Timeout) vì model chạy bằng CPU nội bộ cần thời gian suy luận
            _httpClient.Timeout = TimeSpan.FromMinutes(2);

            _endpoint = configuration["AiSettings:Endpoint"] ?? "http://localhost:11434/v1/chat/completions";
            _model = configuration["AiSettings:Model"] ?? "qwen2.5:3b";
        }

        public async Task<string> GenerateReplyAsync(List<(string Sender, string Content)> history, string systemInstruction = "")
        {
            var messages = new List<object>();

            // 1. Thêm ngữ cảnh dữ liệu từ PostgreSQL
            if (!string.IsNullOrWhiteSpace(systemInstruction))
            {
                messages.Add(new { role = "system", content = systemInstruction });
            }

            // 2. Thêm lịch sử hội thoại gần nhất
            if (history != null)
            {
                foreach (var item in history)
                {
                    if (string.IsNullOrWhiteSpace(item.Content)) continue;
                    string role = item.Sender.Equals("user", StringComparison.OrdinalIgnoreCase) ? "user" : "assistant";
                    messages.Add(new { role = role, content = item.Content });
                }
            }

            var requestBody = new
            {
                model = _model,
                messages = messages,
                stream = false,
                temperature = 0.4
            };

            var jsonContent = new StringContent(
                JsonSerializer.Serialize(requestBody), 
                Encoding.UTF8, 
                "application/json"
            );

            using var response = await _httpClient.PostAsync(_endpoint, jsonContent);
            var responseString = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"Lỗi từ Ollama ({response.StatusCode}): {responseString}");
            }

            using var doc = JsonDocument.Parse(responseString);
            var reply = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            return reply ?? "Ollama không phản hồi nội dung.";
        }
    }
}
