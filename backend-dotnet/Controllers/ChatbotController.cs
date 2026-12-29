using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using RestaurantApi.Models;
using RestaurantApi.Services;

namespace RestaurantApi.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ChatbotController : ControllerBase
    {
        private readonly RagService _ragService;
        private readonly GeminiService _geminiService;
        private readonly ILogger<ChatbotController> _logger;

        private static readonly JsonSerializerOptions CamelJson = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        public ChatbotController(
            RagService ragService,
            GeminiService geminiService,
            ILogger<ChatbotController> logger)
        {
            _ragService = ragService;
            _geminiService = geminiService;
            _logger = logger;
        }

        // GET /api/Chatbot/trang-thai
        [HttpGet("trang-thai")]
        public IActionResult KiemTraTrangThai()
        {
            return Ok(new
            {
                sanSang = _geminiService.IsConfigured(),
                chatModel = _geminiService.ChatModel,
                embeddingModel = _geminiService.EmbeddingModel,
                ragEnabled = true,
                hybridRag = true,
                functionCalling = true,
                streaming = true
            });
        }

        // POST /api/Chatbot/hoi (JSON chuẩn)
        [HttpPost("hoi")]
        public async Task<IActionResult> HoiChatbot([FromBody] ChatbotRequestDto dto, CancellationToken ct)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Message))
            {
                return BadRequest(new ChatbotResponseDto
                {
                    Reply = "Vui lòng nhập câu hỏi để Trợ lý AI Phương Nam hỗ trợ bạn nhé.",
                    ErrorCode = "EMPTY_MESSAGE"
                });
            }

            if (dto.Message.Trim().Length > 1000)
            {
                return BadRequest(new ChatbotResponseDto
                {
                    Reply = "Câu hỏi hơi dài (tối đa 1000 ký tự). Bạn vui lòng rút gọn lại giúp mình nhé.",
                    ErrorCode = "MESSAGE_TOO_LONG"
                });
            }

            try
            {
                var result = await _ragService.TraLoiAsync(dto, ct);
                return Ok(result);
            }
            catch (GeminiApiException ex)
            {
                int status = MapGeminiErrorStatus(ex.ErrorCode);
                return StatusCode(status, new ChatbotResponseDto
                {
                    Reply = ex.Message,
                    ErrorCode = ex.ErrorCode,
                    Suggestions = new List<string>
                    {
                        "Xem thực đơn nhà hàng",
                        "Hướng dẫn đặt bàn trực tuyến"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi không xác định khi xử lý yêu cầu Chatbot");
                return StatusCode(StatusCodes.Status500InternalServerError, new ChatbotResponseDto
                {
                    Reply = "Đã xảy ra lỗi hệ thống khi xử lý câu hỏi. Bạn vui lòng thử lại sau giây lát hoặc gọi hotline 0256 3823 4567.",
                    ErrorCode = "INTERNAL_ERROR"
                });
            }
        }

        // POST /api/Chatbot/hoi-stream (Server-Sent Events Streaming)
        [HttpPost("hoi-stream")]
        public async Task HoiChatbotStream([FromBody] ChatbotRequestDto dto, CancellationToken ct)
        {
            Response.Headers["Content-Type"] = "text/event-stream; charset=utf-8";
            Response.Headers["Cache-Control"] = "no-cache";
            Response.Headers["X-Accel-Buffering"] = "no";

            if (dto == null || string.IsNullOrWhiteSpace(dto.Message))
            {
                await WriteSseEventAsync("error", new
                {
                    reply = "Vui lòng nhập câu hỏi để Trợ lý AI Phương Nam hỗ trợ bạn nhé.",
                    errorCode = "EMPTY_MESSAGE"
                }, ct);
                return;
            }

            if (dto.Message.Trim().Length > 1000)
            {
                await WriteSseEventAsync("error", new
                {
                    reply = "Câu hỏi hơi dài (tối đa 1000 ký tự). Bạn vui lòng rút gọn lại giúp mình nhé.",
                    errorCode = "MESSAGE_TOO_LONG"
                }, ct);
                return;
            }

            try
            {
                var result = await _ragService.TraLoiStreamAsync(
                    dto,
                    onStatus: async statusMsg =>
                    {
                        await WriteSseEventAsync("status", new { message = statusMsg }, ct);
                    },
                    onTextChunk: async delta =>
                    {
                        await WriteSseEventAsync("chunk", new { text = delta }, ct);
                    },
                    ct);

                await WriteSseEventAsync("done", result, ct);
            }
            catch (GeminiApiException ex)
            {
                await WriteSseEventAsync("error", new
                {
                    reply = ex.Message,
                    errorCode = ex.ErrorCode,
                    status = MapGeminiErrorStatus(ex.ErrorCode)
                }, ct);
            }
            catch (OperationCanceledException)
            {
                // Client đóng kết nối
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi streaming Chatbot");
                await WriteSseEventAsync("error", new
                {
                    reply = "Đã xảy ra lỗi hệ thống khi xử lý câu hỏi. Bạn vui lòng thử lại sau giây lát.",
                    errorCode = "INTERNAL_ERROR"
                }, ct);
            }
        }

        private async Task WriteSseEventAsync(string eventName, object payload, CancellationToken ct)
        {
            var json = JsonSerializer.Serialize(payload, CamelJson);
            await Response.WriteAsync($"event: {eventName}\ndata: {json}\n\n", ct);
            await Response.Body.FlushAsync(ct);
        }

        private static int MapGeminiErrorStatus(string errorCode) => errorCode switch
        {
            "QUOTA_EXCEEDED" => StatusCodes.Status429TooManyRequests,
            "MISSING_API_KEY" or "INVALID_API_KEY" => StatusCodes.Status503ServiceUnavailable,
            "TIMEOUT" => StatusCodes.Status504GatewayTimeout,
            _ => StatusCodes.Status502BadGateway
        };
    }
}
