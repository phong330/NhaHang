using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RestaurantApi.Services
{
    /// <summary>
    /// Đọc file Word (.docx) chuẩn OpenXML bằng thư viện có sẵn của .NET (ZipArchive + XDocument)
    /// và tự động chia thành các KnowledgeChunk theo mục tiêu đề (Heading) để phục vụ Hybrid RAG.
    /// Mở file ở chế độ FileShare.ReadWrite nên không bị khóa khi mở xem/sửa bằng Microsoft Word.
    /// </summary>
    public static class WordKnowledgeLoader
    {
        private static readonly XNamespace W = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        private static readonly Regex NumberedHeadingRegex = new(@"^\d+\.\s+\S+", RegexOptions.Compiled);
        private const int MaxChunkLength = 950;

        public static string? ResolveDocxPath(string contentRootPath, string? configuredPath)
        {
            var candidates = new List<string>();
            if (!string.IsNullOrWhiteSpace(configuredPath))
            {
                candidates.Add(Path.IsPathRooted(configuredPath)
                    ? configuredPath
                    : Path.GetFullPath(Path.Combine(contentRootPath, configuredPath)));
            }

            candidates.Add(Path.GetFullPath(Path.Combine(contentRootPath, "..", "docs", "Kiến thức Chatbot Nhà hàng Phương Nam.docx")));
            candidates.Add(Path.Combine(contentRootPath, "docs", "Kiến thức Chatbot Nhà hàng Phương Nam.docx"));
            candidates.Add(Path.Combine(contentRootPath, "Kiến thức Chatbot Nhà hàng Phương Nam.docx"));
            candidates.Add(Path.GetFullPath(Path.Combine(contentRootPath, "..", "docs", "Kien_Thuc_Chatbot_Nha_Hang_Phuong_Nam.docx")));

            return candidates.FirstOrDefault(File.Exists);
        }

        public static List<KnowledgeChunk> LoadChunksFromDocx(string filePath)
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var archive = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false);
            var docEntry = archive.GetEntry("word/document.xml");
            if (docEntry == null)
                return new List<KnowledgeChunk>();

            XDocument xdoc;
            using (var entryStream = docEntry.Open())
            {
                xdoc = XDocument.Load(entryStream);
            }

            var body = xdoc.Root?.Element(W + "body");
            if (body == null)
                return new List<KnowledgeChunk>();

            var sections = new List<(string Title, List<string> Paragraphs)>();
            string currentTitle = "Thông tin Nhà hàng Phương Nam";
            var currentParagraphs = new List<string>();

            foreach (var p in body.Elements(W + "p"))
            {
                var text = ExtractParagraphText(p);
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                var styleVal = p.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val")?.Value ?? "";

                // Bỏ qua dòng tiêu đề tài liệu (Title)
                if (string.Equals(styleVal, "Title", StringComparison.OrdinalIgnoreCase))
                    continue;

                bool isHeading = styleVal.StartsWith("Heading", StringComparison.OrdinalIgnoreCase)
                    || styleVal.StartsWith("heading", StringComparison.OrdinalIgnoreCase)
                    || (NumberedHeadingRegex.IsMatch(text) && text.Length <= 110);

                if (isHeading)
                {
                    if (currentParagraphs.Count > 0)
                    {
                        sections.Add((currentTitle, new List<string>(currentParagraphs)));
                        currentParagraphs.Clear();
                    }
                    currentTitle = Regex.Replace(text, @"^\d+\.\s*", "").Trim();
                }
                else
                {
                    currentParagraphs.Add(text);
                }
            }

            if (currentParagraphs.Count > 0)
            {
                sections.Add((currentTitle, currentParagraphs));
            }

            // Chuyển các mục thành KnowledgeChunk, tự tách thêm nếu một mục quá dài
            var chunks = new List<KnowledgeChunk>();
            int idx = 1;
            foreach (var (title, paragraphs) in sections)
            {
                var buffer = new StringBuilder();
                int part = 1;
                foreach (var para in paragraphs)
                {
                    if (buffer.Length > 0 && buffer.Length + para.Length + 1 > MaxChunkLength)
                    {
                        chunks.Add(new KnowledgeChunk
                        {
                            Id = $"docx-{idx}-{part}",
                            Title = part == 1 ? title : $"{title} (phần {part})",
                            Category = InferCategory(title),
                            Content = buffer.ToString().Trim()
                        });
                        buffer.Clear();
                        part++;
                    }
                    if (buffer.Length > 0) buffer.Append(' ');
                    buffer.Append(para);
                }

                if (buffer.Length > 0)
                {
                    chunks.Add(new KnowledgeChunk
                    {
                        Id = $"docx-{idx}-{part}",
                        Title = part == 1 ? title : $"{title} (phần {part})",
                        Category = InferCategory(title),
                        Content = buffer.ToString().Trim()
                    });
                }
                idx++;
            }

            return chunks;
        }

        private static string ExtractParagraphText(XElement paragraph)
        {
            var sb = new StringBuilder();
            foreach (var node in paragraph.Descendants())
            {
                if (node.Name == W + "t")
                {
                    sb.Append(node.Value);
                }
                else if (node.Name == W + "tab")
                {
                    sb.Append(' ');
                }
                else if (node.Name == W + "br")
                {
                    sb.Append(' ');
                }
            }
            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }

        private static string InferCategory(string title)
        {
            var norm = ChatbotToolExecutor.NormalizeText(title);
            if (norm.Contains("coc") || norm.Contains("vietqr") || norm.Contains("thanh toan")) return "ThanhToan";
            if (norm.Contains("quy trinh") || norm.Contains("dat ban")) return "DatBan";
            if (norm.Contains("huy") || norm.Contains("giu ban") || norm.Contains("quy dinh")) return "ChinhSach";
            if (norm.Contains("khong gian") || norm.Contains("khu vuc") || norm.Contains("ban an")) return "KhongGian";
            if (norm.Contains("thuc don") || norm.Contains("mon") || norm.Contains("thuong gap")) return "ThucDon";
            return "GioiThieu";
        }
    }
}
