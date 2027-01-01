using System.Collections.Concurrent;
using System.Text;
using RestaurantApi.Models;

namespace RestaurantApi.Services
{
    public class KnowledgeChunk
    {
        public string Id { get; set; } = "";
        public string Title { get; set; } = "";
        public string Category { get; set; } = "";
        public string Content { get; set; } = "";
        public float[]? Embedding { get; set; }
    }

    /// <summary>
    /// Điều phối Hybrid RAG (Semantic Embedding + Cosine Similarity + Keyword Fusion + Cache)
    /// kết hợp Gemini Function Calling truy vấn SQL Server chỉ đọc và hỗ trợ Streaming SSE.
    /// </summary>
    public class RagService
    {
        private readonly GeminiService _gemini;
        private readonly ChatbotToolExecutor _toolExecutor;
        private readonly IWebHostEnvironment _env;
        private readonly IConfiguration _config;
        private readonly ILogger<RagService> _logger;

        // Cache embedding cho kho tri thức (tự nạp lại khi file Word thay đổi) + cache embedding câu hỏi người dùng
        private static readonly SemaphoreSlim _indexLock = new(1, 1);
        private static List<KnowledgeChunk>? _cachedChunks;
        private static bool _embeddingsReady = false;
        private static string? _loadedDocxPath;
        private static DateTime _loadedDocxWriteUtc = DateTime.MinValue;
        private static readonly ConcurrentDictionary<string, float[]> _queryEmbeddingCache = new();
        private const int MaxQueryCacheEntries = 200;

        public RagService(
            GeminiService gemini,
            ChatbotToolExecutor toolExecutor,
            IWebHostEnvironment env,
            IConfiguration config,
            ILogger<RagService> logger)
        {
            _gemini = gemini;
            _toolExecutor = toolExecutor;
            _env = env;
            _config = config;
            _logger = logger;
        }

        public Task<ChatbotResponseDto> TraLoiAsync(ChatbotRequestDto request, CancellationToken ct = default)
        {
            return ProcessConversationAsync(request, onStatus: null, onTextChunk: null, enableStreaming: false, ct);
        }

        public Task<ChatbotResponseDto> TraLoiStreamAsync(
            ChatbotRequestDto request,
            Func<string, Task> onStatus,
            Func<string, Task> onTextChunk,
            CancellationToken ct = default)
        {
            return ProcessConversationAsync(request, onStatus, onTextChunk, enableStreaming: true, ct);
        }

        private async Task<ChatbotResponseDto> ProcessConversationAsync(
            ChatbotRequestDto request,
            Func<string, Task>? onStatus,
            Func<string, Task>? onTextChunk,
            bool enableStreaming,
            CancellationToken ct)
        {
            var question = (request.Message ?? "").Trim();
            var history = request.History ?? new List<ChatHistoryMessageDto>();

            // 1. Tự động nhận diện ý định khách hàng (Intent Detection)
            var intent = DetectIntent(question);

            // 2. Hybrid RAG: Kết hợp Semantic Search (Embedding + Cosine Similarity) & Keyword Search -> Top-K (3)
            if (onStatus != null)
            {
                await onStatus("Đang tìm kiếm thông tin nhà hàng...");
            }

            var retrievedChunks = await RetrieveHybridChunksAsync(question, topK: 3, ct);
            var sources = retrievedChunks.Select(c => c.Title).ToList();

            // 3. Xây dựng System Instruction & Contents (Multi-turn Conversation + Hybrid RAG context)
            var systemInstruction = BuildSystemInstruction();
            var contents = BuildGeminiContents(history, retrievedChunks, question, intent);
            var tools = ChatbotToolExecutor.GetGeminiToolDeclarations();

            var collectedDishes = new List<ChatbotDishCardDto>();
            var collectedTables = new List<ChatbotTableCardDto>();
            ChatbotBookingContextDto? bookingContext = null;
            decimal? estimatedTotal = null;
            var toolsCalled = new List<string>();
            bool usedLiveDb = false;

            // 4. Vòng lặp Gemini Function Calling (tối đa 2 vòng để bảo vệ quota miễn phí & tốc độ)
            string finalReply = "";
            const int maxToolRounds = 2;

            for (int round = 0; round < maxToolRounds; round++)
            {
                var turn = await _gemini.GenerateTurnWithToolsAsync(systemInstruction, contents, tools, ct);

                if (turn.FunctionCalls.Count == 0)
                {
                    finalReply = turn.Text ?? "Xin lỗi, tôi chưa tạo được câu trả lời phù hợp. Bạn vui lòng thử hỏi lại nhé.";
                    if (enableStreaming && onTextChunk != null)
                    {
                        await EmitSmoothChunksAsync(finalReply, onTextChunk, ct);
                    }
                    break;
                }

                // Thêm lượt model yêu cầu gọi hàm vào hội thoại
                if (turn.RawModelContent.HasValue)
                {
                    contents.Add(turn.RawModelContent.Value);
                }

                var functionResponseParts = new List<object>();

                foreach (var call in turn.FunctionCalls)
                {
                    if (onStatus != null)
                    {
                        await onStatus(ChatbotToolExecutor.GetStatusTextForTool(call.Name));
                    }

                    var execResult = await _toolExecutor.ExecuteAsync(call.Name, call.Args, ct);
                    toolsCalled.Add(call.Name);
                    usedLiveDb = true;

                    if (!string.IsNullOrWhiteSpace(execResult.SourceLabel))
                    {
                        sources.Add(execResult.SourceLabel);
                    }

                    foreach (var card in execResult.DishCards)
                    {
                        if (!collectedDishes.Any(d => d.Id == card.Id))
                        {
                            collectedDishes.Add(card);
                        }
                    }

                    foreach (var tCard in execResult.TableCards)
                    {
                        if (!collectedTables.Any(t => t.Id == tCard.Id))
                        {
                            collectedTables.Add(tCard);
                        }
                    }

                    if (execResult.BookingContext != null)
                    {
                        bookingContext = execResult.BookingContext;
                    }

                    if (execResult.EstimatedTotal.HasValue)
                    {
                        estimatedTotal = execResult.EstimatedTotal;
                    }

                    functionResponseParts.Add(new
                    {
                        functionResponse = new
                        {
                            name = call.Name,
                            response = execResult.ResponsePayload
                        }
                    });
                }

                // Trả kết quả SQL Server thực tế lại cho Gemini
                contents.Add(new
                {
                    role = "user",
                    parts = functionResponseParts
                });

                // Sau khi đã có dữ liệu thật từ SQL Server, phát câu trả lời cuối cùng dạng Streaming thực sự (SSE)
                if (enableStreaming && onTextChunk != null)
                {
                    finalReply = await _gemini.StreamGenerateChatAsync(systemInstruction, contents, onTextChunk, ct);
                    break;
                }
            }

            // Nếu chế độ không streaming kết thúc vòng tool mà chưa có finalReply thì gọi thêm 1 lượt sinh văn bản cuối
            if (string.IsNullOrWhiteSpace(finalReply))
            {
                var finalTurn = await _gemini.GenerateTurnWithToolsAsync(systemInstruction, contents, tools: null, ct);
                finalReply = finalTurn.Text ?? "Xin lỗi, tôi chưa thể tổng hợp câu trả lời lúc này.";
                if (enableStreaming && onTextChunk != null)
                {
                    await EmitSmoothChunksAsync(finalReply, onTextChunk, ct);
                }
            }

            // Giới hạn tối đa 6 thẻ món ăn và 4 thẻ bàn gọn đẹp trong 1 tin nhắn
            var dishCards = collectedDishes.Take(6).ToList();
            var tableCards = collectedTables.Take(4).ToList();
            if (!estimatedTotal.HasValue && dishCards.Count > 1 && toolsCalled.Contains("suggest_menu_by_budget"))
            {
                estimatedTotal = dishCards.Sum(d => d.Gia);
            }

            return new ChatbotResponseDto
            {
                Reply = finalReply,
                Intent = intent,
                Dishes = dishCards,
                Tables = tableCards,
                BookingContext = bookingContext,
                EstimatedTotal = estimatedTotal,
                Sources = sources.Distinct().ToList(),
                ToolsCalled = toolsCalled.Distinct().ToList(),
                Suggestions = BuildFollowUpSuggestions(intent, toolsCalled),
                UsedLiveDatabase = usedLiveDb,
                UsedHybridRag = true
            };
        }

        private static string BuildSystemInstruction() => """
            Bạn là nhân viên lễ tân & tư vấn ẩm thực của Nhà hàng Phương Nam (TP. Quy Nhơn, Bình Định).

            PHONG CÁCH GIAO TIẾP (RẤT QUAN TRỌNG):
            - Nói chuyện tự nhiên, ấm áp, tinh tế như người thật đang tiếp khách tại nhà hàng fine dining (xưng "em" hoặc "mình", gọi khách là "anh/chị" hoặc "bạn" nhất quán).
            - ĐA DẠNG CÁCH MỞ ĐẦU: Không lặp lại câu "Chào bạn, Nhà hàng Phương Nam..." ở các lượt tiếp theo. Nếu đang trong mạch hội thoại, đi thẳng vào câu trả lời.
            - KHÔNG LẶP LẠI thông tin đã nói ở các lượt trước; chỉ bổ sung điều mới khách đang cần.
            - Diễn đạt ngắn gọn, mạch lạc (2–4 câu tự nhiên hoặc gạch đầu dòng cực gọn khi cần liệt kê). Khi có thẻ món ăn hoặc thẻ bàn hiển thị kèm bên dưới, chỉ tóm tắt điểm hấp dẫn nhất thay vì liệt kê lại toàn bộ chi tiết dài dòng.
            - Khéo léo gợi mở giúp khách dễ quyết định đặt bàn (ví dụ hỏi thêm khung giờ dự kiến, số lượng khách hoặc mời xem bàn trống), nhưng tự nhiên, không ép buộc và không lặp cùng một câu kết.

            CÁCH TRA CỨU DỮ LIỆU:
            - Khi khách hỏi món ăn, giá tiền, món nổi bật, món chay, hải sản, đồ uống -> BẮT BUỘC gọi `search_menu` hoặc `get_menu_categories`.
            - Khi khách nhờ gợi ý thực đơn theo ngân sách và số khách -> BẮT BUỘC gọi `suggest_menu_by_budget`.
            - Khi khách hỏi bàn trống theo ngày/giờ/số người -> BẮT BUỘC gọi `check_table_availability` (tự quy đổi 'hôm nay', 'ngày mai' theo giờ Việt Nam hiện tại).
            - Khi khách hỏi thông tin nhà hàng, giờ mở cửa, địa chỉ, quy trình đặt bàn, chính sách đặt cọc/hủy đơn -> trả lời trực tiếp từ phần KIẾN THỨC NHÀ HÀNG.

            QUY TẮC AN TOÀN BẮT BUỘC:
            1. CHỈ dùng dữ liệu từ kết quả tra cứu thực tế và KIẾN THỨC NHÀ HÀNG. TUYỆT ĐỐI KHÔNG bịa món, giá tiền, tình trạng bàn hay ưu đãi không có thật.
            2. KHÔNG nhắc tới thuật ngữ kỹ thuật như RAG, Embedding, Cosine Similarity, Function Calling, SQL Server hay tên file Word.
            3. Không tự xác nhận đặt bàn, không tự xác nhận thanh toán, không yêu cầu mật khẩu hay thông tin thẻ ngân hàng.
            4. Nếu khách hỏi ngoài phạm vi nhà hàng, từ chối nhẹ nhàng và mời khách hỏi về thực đơn hoặc đặt bàn. Nếu thông tin nhà hàng chưa có trong dữ liệu, hướng dẫn liên hệ hotline 0256 3823 4567.
            """;

        private static List<object> BuildGeminiContents(
            List<ChatHistoryMessageDto> history,
            List<KnowledgeChunk> retrievedChunks,
            string question,
            string intent)
        {
            var contents = new List<object>();

            // Ghi nhớ ngữ cảnh Multi-turn (tối ưu token: lấy tối đa 8 lượt gần nhất, mỗi lượt tối đa 800 ký tự)
            foreach (var msg in history.TakeLast(8))
            {
                if (string.IsNullOrWhiteSpace(msg.Text)) continue;
                var role = string.Equals(msg.Role, "model", StringComparison.OrdinalIgnoreCase) ? "model" : "user";
                var safeText = msg.Text.Length > 800 ? msg.Text[..800] : msg.Text;
                contents.Add(new
                {
                    role,
                    parts = new[] { new { text = safeText } }
                });
            }

            var gioVn = LichDatBan.GioHienTai();
            var prompt = new StringBuilder();
            prompt.AppendLine($"Thời điểm hiện tại (giờ Việt Nam): {gioVn:yyyy-MM-dd HH:mm} (Ngày {gioVn:dd/MM/yyyy}).");
            prompt.AppendLine($"Ý định nhận diện: {intent}.");
            prompt.AppendLine();
            prompt.AppendLine("=== KIẾN THỨC NHÀ HÀNG ===");
            foreach (var chunk in retrievedChunks)
            {
                prompt.AppendLine($"[{chunk.Title}] {chunk.Content}");
            }
            prompt.AppendLine();
            prompt.AppendLine("=== CÂU HỎI KHÁCH HÀNG ===");
            prompt.AppendLine(question);

            contents.Add(new
            {
                role = "user",
                parts = new[] { new { text = prompt.ToString() } }
            });

            return contents;
        }

        /// <summary>
        /// Hybrid RAG: Kết hợp Semantic Search (Embedding + Cosine Similarity) và Keyword Search (Title + Token Overlap).
        /// </summary>
        private async Task<List<KnowledgeChunk>> RetrieveHybridChunksAsync(string query, int topK, CancellationToken ct)
        {
            await EnsureKnowledgeBaseReadyAsync(ct);
            var chunks = _cachedChunks ?? BuildStaticKnowledgeChunks();

            float[]? queryEmbedding = null;
            if (_embeddingsReady)
            {
                queryEmbedding = await GetOrCreateQueryEmbeddingAsync(query, ct);
            }

            const double semanticWeight = 0.68;
            const double keywordWeight = 0.32;

            var scored = chunks.Select(chunk =>
            {
                double kwScore = KeywordSearchScore(query, chunk);
                double semScore = 0;

                if (queryEmbedding != null && chunk.Embedding != null && chunk.Embedding.Length == queryEmbedding.Length)
                {
                    semScore = Math.Max(0, CosineSimilarity(queryEmbedding, chunk.Embedding));
                }

                double hybridScore = queryEmbedding != null
                    ? (semanticWeight * semScore) + (keywordWeight * kwScore)
                    : kwScore;

                return new { Chunk = chunk, Score = hybridScore };
            })
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .Select(x => x.Chunk)
            .ToList();

            return scored;
        }

        private async Task<float[]?> GetOrCreateQueryEmbeddingAsync(string query, CancellationToken ct)
        {
            var cacheKey = ChatbotToolExecutor.NormalizeText(query);
            if (_queryEmbeddingCache.TryGetValue(cacheKey, out var cached))
            {
                return cached;
            }

            try
            {
                var vector = await _gemini.CreateEmbeddingAsync(query, ct);
                if (_queryEmbeddingCache.Count >= MaxQueryCacheEntries)
                {
                    _queryEmbeddingCache.Clear();
                }
                _queryEmbeddingCache[cacheKey] = vector;
                return vector;
            }
            catch (GeminiApiException)
            {
                throw; // Để controller trả mã lỗi quota / API key rõ ràng
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Không tạo được query embedding, dùng Keyword Search fallback.");
                return null;
            }
        }

        private async Task EnsureKnowledgeBaseReadyAsync(CancellationToken ct)
        {
            var docxPath = WordKnowledgeLoader.ResolveDocxPath(_env.ContentRootPath, _config["Gemini:KnowledgeDocPath"]);
            var currentWriteUtc = docxPath != null ? File.GetLastWriteTimeUtc(docxPath) : DateTime.MinValue;
            bool docChanged = docxPath != _loadedDocxPath || currentWriteUtc != _loadedDocxWriteUtc;

            if (_cachedChunks != null && _embeddingsReady && !docChanged)
                return;

            await _indexLock.WaitAsync(ct);
            try
            {
                docxPath = WordKnowledgeLoader.ResolveDocxPath(_env.ContentRootPath, _config["Gemini:KnowledgeDocPath"]);
                currentWriteUtc = docxPath != null ? File.GetLastWriteTimeUtc(docxPath) : DateTime.MinValue;
                docChanged = docxPath != _loadedDocxPath || currentWriteUtc != _loadedDocxWriteUtc;

                if (_cachedChunks == null || docChanged)
                {
                    List<KnowledgeChunk>? loaded = null;
                    if (!string.IsNullOrEmpty(docxPath))
                    {
                        try
                        {
                            var fromDocx = WordKnowledgeLoader.LoadChunksFromDocx(docxPath);
                            if (fromDocx.Count > 0)
                            {
                                loaded = fromDocx;
                                _logger.LogInformation("Đã nạp {Count} chunk tri thức từ file Word: {Path}", fromDocx.Count, docxPath);
                            }
                        }
                        catch (Exception ex)
                        {
                            _logger.LogWarning(ex, "Không đọc được file Word tri thức tại {Path}, dùng dữ liệu dự phòng.", docxPath);
                        }
                    }

                    _cachedChunks = loaded ?? BuildStaticKnowledgeChunks();
                    _loadedDocxPath = docxPath;
                    _loadedDocxWriteUtc = currentWriteUtc;
                    _embeddingsReady = false;
                }

                if (_embeddingsReady || !_gemini.IsConfigured())
                    return;

                var chunksToEmbed = _cachedChunks.Where(c => c.Embedding == null).ToList();
                if (chunksToEmbed.Count > 0)
                {
                    await Task.WhenAll(chunksToEmbed.Select(async chunk =>
                    {
                        var textToEmbed = $"{chunk.Title}\n{chunk.Content}";
                        chunk.Embedding = await _gemini.CreateEmbeddingAsync(textToEmbed, ct);
                    }));
                }

                _embeddingsReady = _cachedChunks.All(c => c.Embedding != null);
            }
            catch (GeminiApiException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Khởi tạo embedding RAG chưa hoàn tất, sẽ thử lại sau.");
            }
            finally
            {
                _indexLock.Release();
            }
        }

        private static double CosineSimilarity(float[] a, float[] b)
        {
            if (a.Length == 0 || a.Length != b.Length) return 0;
            double dot = 0, normA = 0, normB = 0;
            for (int i = 0; i < a.Length; i++)
            {
                dot += a[i] * b[i];
                normA += a[i] * a[i];
                normB += b[i] * b[i];
            }
            if (normA == 0 || normB == 0) return 0;
            return dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
        }

        /// <summary>
        /// Chấm điểm Keyword Search (Unigram + Bigram + ưu tiên khớp tiêu đề chunk).
        /// </summary>
        private static double KeywordSearchScore(string query, KnowledgeChunk chunk)
        {
            var normQ = ChatbotToolExecutor.NormalizeText(query);
            var qTokens = normQ.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(t => t.Length > 1)
                .Distinct()
                .ToList();

            if (qTokens.Count == 0) return 0;

            var normTitle = ChatbotToolExecutor.NormalizeText(chunk.Title);
            var normContent = ChatbotToolExecutor.NormalizeText(chunk.Content);

            double score = 0;
            foreach (var token in qTokens)
            {
                if (normTitle.Contains(token)) score += 1.5;
                else if (normContent.Contains(token)) score += 1.0;
            }

            // Cộng điểm cho cụm 2 từ (bigram) khớp chính xác
            var rawWords = normQ.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < rawWords.Length - 1; i++)
            {
                var bigram = $"{rawWords[i]} {rawWords[i + 1]}";
                if (normTitle.Contains(bigram) || normContent.Contains(bigram))
                {
                    score += 0.8;
                }
            }

            return Math.Min(1.0, score / (qTokens.Count * 1.6));
        }

        public static string DetectIntent(string question)
        {
            var norm = ChatbotToolExecutor.NormalizeText(question);

            if (ContainsAny(norm, "ngan sach", "combo", "set an", "tam gia", "khoang", "trieu", "00k", "goi y thuc don"))
                return "budget_combo";

            if (ContainsAny(norm, "ban trong", "con ban", "dat ban", "cho ngoi", "phong vip", "khu a", "khu b", "hom nay", "ngay mai", "toi nay", "trua nay"))
                return "table_availability";

            if (ContainsAny(norm, "vietqr", "dat coc", "chuyen khoan", "huy don", "quy trinh", "huong dan", "cach dat", "thanh toan"))
                return "booking_guide";

            if (ContainsAny(norm, "mon", "thuc don", "menu", "gia", "hai san", "khai vi", "mon chay", "do uong", "trang mieng", "lau", "tom", "ca", "bo", "ga", "noi bat"))
                return "menu_search";

            return "general_info";
        }

        private static bool ContainsAny(string text, params string[] keywords) =>
            keywords.Any(k => text.Contains(k, StringComparison.OrdinalIgnoreCase));

        private static List<string> BuildFollowUpSuggestions(string intent, List<string> toolsCalled)
        {
            var tableChip = LichDatBan.GioHienTai().Hour >= 18
                ? "Bàn trống ngày mai 19:00"
                : "Bàn trống tối nay 19:00";

            if (intent == "table_availability" || toolsCalled.Contains("check_table_availability"))
            {
                return new List<string>
                {
                    "Gợi ý menu 4 người 800k",
                    "Chính sách đặt cọc",
                    "Xem khu VIP"
                };
            }

            if (intent == "budget_combo" || intent == "menu_search" || toolsCalled.Contains("search_menu") || toolsCalled.Contains("suggest_menu_by_budget"))
            {
                return new List<string>
                {
                    tableChip,
                    "Xem món chay",
                    "Chính sách đặt cọc"
                };
            }

            return new List<string>
            {
                "Món nổi bật",
                "Gợi ý menu 4 người 800k",
                tableChip
            };
        }

        private static async Task EmitSmoothChunksAsync(string text, Func<string, Task> onChunk, CancellationToken ct)
        {
            const int chunkSize = 36;
            for (int i = 0; i < text.Length && !ct.IsCancellationRequested; i += chunkSize)
            {
                var part = text.Substring(i, Math.Min(chunkSize, text.Length - i));
                await onChunk(part);
                await Task.Delay(6, ct);
            }
        }

        private static List<KnowledgeChunk> BuildStaticKnowledgeChunks()
        {
            return new List<KnowledgeChunk>
            {
                new()
                {
                    Id = "info-general",
                    Title = "Thông tin chung Nhà hàng Phương Nam",
                    Category = "GioiThieu",
                    Content = "Nhà hàng Phương Nam chuyên ẩm thực truyền thống Nam Bộ và hải sản cao cấp. " +
                              "Địa chỉ: Gần Đại học Quy Nhơn, 170 An Dương Vương, TP. Quy Nhơn, Bình Định. " +
                              "Giờ mở cửa: Thứ 2 đến Chủ nhật, từ 10:00 đến 22:00. " +
                              "Hotline đặt bàn & hỗ trợ: 0256 3823 4567. Email liên hệ: lienhe@phuongnam.vn."
                },
                new()
                {
                    Id = "booking-process",
                    Title = "Quy trình đặt bàn trực tuyến 4 bước",
                    Category = "DatBan",
                    Content = "Để đặt bàn trên website Nhà hàng Phương Nam, khách hàng đăng nhập (Email/Mật khẩu hoặc Google), vào mục 'Đặt bàn' và thực hiện 4 bước: " +
                              "Bước 1 (Thời gian & Khách): Chọn ngày đến, lượt cách nhau 30 phút trong ca trưa 10:00–13:30 hoặc ca tối 17:00–20:30, số khách và ghi chú. Đặt trước giờ đến hơn 15 phút theo giờ Việt Nam. " +
                              "Bước 2 (Chọn bàn ăn): Chọn bàn trống theo Khu vực A, Khu vực B hoặc Khu VIP. " +
                              "Bước 3 (Đặt món trước - không bắt buộc): Chọn trước món để bếp chuẩn bị. " +
                              "Bước 4 (Xác nhận & Cọc): Kiểm tra hóa đơn và chọn thanh toán tại quầy hoặc chuyển khoản cọc VietQR."
                },
                new()
                {
                    Id = "payment-vietqr",
                    Title = "Chính sách đặt cọc & thanh toán VietQR",
                    Category = "ThanhToan",
                    Content = "Website hỗ trợ 2 hình thức: " +
                              "1) Không cần đặt cọc (thanh toán tại quầy): Áp dụng cho bàn thường (Khu A hoặc Khu B) từ 5 khách trở xuống và không đặt món trước. Đơn ở trạng thái Chờ duyệt, nhà hàng giữ bàn tối đa 15 phút kể từ giờ hẹn; mỗi tài khoản tối đa 2 đơn không cọc đang chờ duyệt cùng lúc. " +
                              "2) Bắt buộc đặt cọc qua VietQR: Áp dụng khi đặt Khu VIP, đi từ 6 khách trở lên (hoặc chọn bàn từ 6 chỗ), hoặc có đặt món trước. Tiền cọc lấy theo đúng mức cọc của bàn đã chọn kèm mã đơn. Sau khi chuyển khoản và bấm 'Báo đã chuyển cọc', nhân viên/quản trị viên đối soát và xác nhận đơn sang trạng thái Đã xác nhận, giữ bàn tối đa 30 phút kể từ giờ hẹn. " +
                              $"Đơn chờ cọc giữ bàn trong {ThoiHanCoc.SoPhutGiuBan} phút kể từ lúc tạo. Nếu quá hạn chưa thanh toán cọc, bàn sẽ được nhả lại. " +
                              "Khách có thể mở lại mã QR còn hạn trong mục 'Lịch sử đặt bàn' -> nút 'Quét mã cọc'."
                },
                new()
                {
                    Id = "booking-rules",
                    Title = "Quy định khung giờ giữ bàn và hủy đơn",
                    Category = "ChinhSach",
                    Content = "Mỗi lượt đặt bàn được giữ chỗ trong khung 2 tiếng kể từ giờ hẹn đến. " +
                              "Hệ thống không nhận đặt bàn cho thời gian đã qua. " +
                              "Khách có thể tự hủy đơn 'Chờ duyệt' chưa báo chuyển cọc hoặc thanh toán cọc nếu còn ít nhất 2 giờ trước giờ đến. " +
                              "Cần thay đổi sát giờ hoặc khi đã xác nhận, vui lòng gọi hotline 0256 3823 4567."
                },
                new()
                {
                    Id = "website-guide",
                    Title = "Hướng dẫn sử dụng website Nhà hàng Phương Nam",
                    Category = "HuongDan",
                    Content = "Website gồm: Trang chủ (giới thiệu, món nổi bật, đặt bàn nhanh, bản đồ), " +
                              "Thực đơn (phân trang 12 món/trang, tìm kiếm, sắp xếp giá, lọc 6 danh mục: Khai vị, Món chính, Hải sản, Món chay, Đồ uống, Tráng miệng), " +
                              "Lịch sử đặt bàn (lọc đơn, xuất Excel, quét lại VietQR), và nút chuyển Sáng/Tối ở thanh điều hướng."
                },
                new()
                {
                    Id = "table-areas",
                    Title = "Không gian và các khu vực bàn ăn",
                    Category = "KhongGian",
                    Content = "Nhà hàng có 3 khu vực: Khu vực A (Phòng thường ấm cúng, lịch sự), " +
                              "Khu vực B (Sân vườn mở, thoáng mát), và Khu VIP (Phòng riêng sang trọng, cách âm, phù hợp tiếp khách/tiệc). " +
                              "Sức chứa và tiền cọc từng bàn được lấy trực tiếp từ SQL Server."
                }
            };
        }
    }
}
