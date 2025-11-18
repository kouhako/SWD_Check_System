using System.Text;
using System.Text.Json;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace SWDAnalysisTool.Services;

/// <summary>
/// Lớp dịch vụ chính chịu trách nhiệm xử lý các bài nộp (submissions) từ tệp Word (.docx)
/// và thực hiện kiểm tra mức độ trùng lặp ngữ nghĩa sử dụng Gemini API.
/// </summary>
public class SubmissionProcessorService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<SubmissionProcessorService> _logger;
    private readonly string _imagesOutputPath;
    private readonly string _geminiApiKey;
    private readonly string _geminiApiUrl;

    /// <summary>
    /// Khởi tạo dịch vụ xử lý bài nộp
    /// </summary>
    /// <param name="httpClient">HttpClient để thực hiện các cuộc gọi API bên ngoài</param>
    /// <param name="logger">Logger để ghi lại các hoạt động và lỗi</param>
    /// <param name="imagesOutputPath">Đường dẫn thư mục để lưu các hình ảnh đã trích xuất</param>
    /// <param name="geminiApiKey">API Key cho Gemini API</param>
    /// <param name="geminiApiUrl">URL endpoint của Gemini API (mặc định: https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-preview-09-2025:generateContent)</param>
    public SubmissionProcessorService(
        HttpClient httpClient,
        ILogger<SubmissionProcessorService> logger,
        string imagesOutputPath,
        string geminiApiKey,
        string geminiApiUrl = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-preview-09-2025:generateContent")
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _imagesOutputPath = imagesOutputPath ?? throw new ArgumentNullException(nameof(imagesOutputPath));
        _geminiApiKey = geminiApiKey ?? throw new ArgumentNullException(nameof(geminiApiKey));
        _geminiApiUrl = geminiApiUrl;

        // Đảm bảo thư mục lưu hình ảnh tồn tại
        if (!Directory.Exists(_imagesOutputPath))
        {
            Directory.CreateDirectory(_imagesOutputPath);
            _logger.LogInformation("Đã tạo thư mục lưu hình ảnh: {Path}", _imagesOutputPath);
        }
    }

    /// <summary>
    /// Phương thức trích xuất nội dung văn bản và hình ảnh từ tệp Word (.docx)
    /// </summary>
    /// <param name="docxFilePath">Đường dẫn đầy đủ đến tệp .docx cần xử lý</param>
    /// <param name="submissionId">ID của bài nộp để đặt tên file hình ảnh</param>
    /// <returns>Đối tượng chứa văn bản đã trích xuất và danh sách đường dẫn hình ảnh</returns>
    /// <exception cref="FileNotFoundException">Ném ra khi tệp không tồn tại</exception>
    /// <exception cref="Exception">Ném ra khi có lỗi trong quá trình xử lý</exception>
    public ExtractionResult ExtractContentAndImages(string docxFilePath, string submissionId)
    {
        if (string.IsNullOrWhiteSpace(docxFilePath))
            throw new ArgumentException("Đường dẫn tệp không được để trống", nameof(docxFilePath));

        if (string.IsNullOrWhiteSpace(submissionId))
            throw new ArgumentException("ID bài nộp không được để trống", nameof(submissionId));

        if (!File.Exists(docxFilePath))
            throw new FileNotFoundException($"Không tìm thấy tệp: {docxFilePath}");

        _logger.LogInformation("Bắt đầu trích xuất nội dung từ tệp: {FilePath}", docxFilePath);

        var extractedText = new StringBuilder();
        var extractedImages = new List<string>();

        try
        {
            // Mở tệp Word sử dụng Open XML SDK
            using (WordprocessingDocument wordDoc = WordprocessingDocument.Open(docxFilePath, false))
            {
                // Lấy phần thân chính của tài liệu
                MainDocumentPart? mainPart = wordDoc.MainDocumentPart;
                if (mainPart == null)
                {
                    throw new Exception("Không thể đọc phần thân chính của tài liệu Word");
                }

                // Trích xuất văn bản từ tất cả các đoạn văn (paragraphs)
                Body? body = mainPart.Document?.Body;
                if (body != null)
                {
                    foreach (var paragraph in body.Elements<Paragraph>())
                    {
                        // Lấy toàn bộ văn bản từ đoạn văn, bao gồm cả các phần tử Text bên trong
                        string paragraphText = paragraph.InnerText;
                        if (!string.IsNullOrWhiteSpace(paragraphText))
                        {
                            extractedText.AppendLine(paragraphText);
                        }
                    }
                }

                _logger.LogInformation("Đã trích xuất {Length} ký tự văn bản", extractedText.Length);

                // Trích xuất và lưu hình ảnh
                // Tài liệu Word lưu hình ảnh trong ImagePart, thường nằm trong MainDocumentPart hoặc các phần khác
                int imageIndex = 1;

                // Kiểm tra trong MainDocumentPart
                if (mainPart.ImageParts != null)
                {
                    foreach (ImagePart imagePart in mainPart.ImageParts)
                    {
                        string? imageFileName = SaveImage(imagePart, submissionId, imageIndex);
                        if (!string.IsNullOrEmpty(imageFileName))
                        {
                            extractedImages.Add(imageFileName);
                            imageIndex++;
                        }
                    }
                }

                // Kiểm tra trong HeaderParts (tiêu đề)
                foreach (var headerPart in mainPart.HeaderParts)
                {
                    if (headerPart.ImageParts != null)
                    {
                        foreach (ImagePart imagePart in headerPart.ImageParts)
                        {
                            string? imageFileName = SaveImage(imagePart, submissionId, imageIndex);
                            if (!string.IsNullOrEmpty(imageFileName))
                            {
                                extractedImages.Add(imageFileName);
                                imageIndex++;
                            }
                        }
                    }
                }

                // Kiểm tra trong FooterParts (chân trang)
                foreach (var footerPart in mainPart.FooterParts)
                {
                    if (footerPart.ImageParts != null)
                    {
                        foreach (ImagePart imagePart in footerPart.ImageParts)
                        {
                            string? imageFileName = SaveImage(imagePart, submissionId, imageIndex);
                            if (!string.IsNullOrEmpty(imageFileName))
                            {
                                extractedImages.Add(imageFileName);
                                imageIndex++;
                            }
                        }
                    }
                }

                _logger.LogInformation("Đã trích xuất {Count} hình ảnh", extractedImages.Count);
            }

            return new ExtractionResult
            {
                ExtractedText = extractedText.ToString(),
                ExtractedImagePaths = extractedImages
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi trích xuất nội dung từ tệp: {FilePath}", docxFilePath);
            throw;
        }
    }

    /// <summary>
    /// Phương thức lưu hình ảnh từ ImagePart ra tệp vật lý
    /// </summary>
    /// <param name="imagePart">ImagePart chứa dữ liệu hình ảnh</param>
    /// <param name="submissionId">ID bài nộp để đặt tên file</param>
    /// <param name="imageIndex">Số thứ tự của hình ảnh</param>
    /// <returns>Đường dẫn tệp hình ảnh đã lưu, hoặc null nếu có lỗi</returns>
    private string? SaveImage(ImagePart imagePart, string submissionId, int imageIndex)
    {
        try
        {
            // Xác định phần mở rộng file dựa trên ContentType của ImagePart
            string extension = GetImageExtension(imagePart.ContentType);
            if (string.IsNullOrEmpty(extension))
            {
                _logger.LogWarning("Không thể xác định định dạng hình ảnh cho ImagePart. ContentType: {ContentType}", imagePart.ContentType);
                extension = ".png"; // Mặc định là PNG
            }

            // Tạo thư mục con theo studentId nếu chưa tồn tại
            string studentImageFolder = Path.Combine(_imagesOutputPath, submissionId);
            if (!Directory.Exists(studentImageFolder))
            {
                Directory.CreateDirectory(studentImageFolder);
            }

            // Tạo tên file theo quy tắc: [SoThuTuHinhAnh].[PhanMoRong]
            string fileName = $"{imageIndex}{extension}";
            string filePath = Path.Combine(studentImageFolder, fileName);

            // Đọc dữ liệu nhị phân từ ImagePart và ghi ra file
            using (Stream imageStream = imagePart.GetStream(FileMode.Open, FileAccess.Read))
            {
                using (FileStream fileStream = new FileStream(filePath, FileMode.Create, FileAccess.Write))
                {
                    imageStream.CopyTo(fileStream);
                }
            }

            _logger.LogDebug("Đã lưu hình ảnh: {FilePath}", filePath);
            return filePath;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lưu hình ảnh {Index} từ bài nộp {SubmissionId}", imageIndex, submissionId);
            return null;
        }
    }

    /// <summary>
    /// Chuyển đổi ContentType của ImagePart thành phần mở rộng file
    /// </summary>
    private string GetImageExtension(string contentType)
    {
        return contentType.ToLower() switch
        {
            "image/png" => ".png",
            "image/jpeg" or "image/jpg" => ".jpeg",
            "image/gif" => ".gif",
            "image/bmp" => ".bmp",
            "image/webp" => ".webp",
            _ => string.Empty
        };
    }

    /// <summary>
    /// Phương thức kiểm tra mức độ trùng lặp ngữ nghĩa giữa hai bài nộp sử dụng Gemini API
    /// </summary>
    /// <param name="textA">Văn bản của bài nộp A (đã được trích xuất từ ExtractContentAndImages)</param>
    /// <param name="textB">Văn bản của bài nộp B (đã được trích xuất từ ExtractContentAndImages)</param>
    /// <returns>Báo cáo chi tiết về mức độ trùng lặp ngữ nghĩa</returns>
    /// <exception cref="ArgumentException">Ném ra khi văn bản đầu vào không hợp lệ</exception>
    /// <exception cref="HttpRequestException">Ném ra khi có lỗi trong quá trình gọi API</exception>
    public async Task<SimilarityReport> CheckSemanticSimilarity(string textA, string textB)
    {
        if (string.IsNullOrWhiteSpace(textA))
            throw new ArgumentException("Văn bản bài nộp A không được để trống", nameof(textA));

        if (string.IsNullOrWhiteSpace(textB))
            throw new ArgumentException("Văn bản bài nộp B không được để trống", nameof(textB));

        _logger.LogInformation("Bắt đầu kiểm tra mức độ trùng lặp ngữ nghĩa giữa hai bài nộp");

        try
        {
            // Xây dựng System Instruction để định rõ vai trò của AI
            string systemInstruction = "Act as a professional semantic plagiarism and similarity analysis tool. " +
                "Your task is to analyze two text submissions and provide a detailed report on their semantic similarity, " +
                "identifying potential plagiarism, similar ideas, and structural similarities.";

            // Xây dựng User Prompt chứa cả hai đoạn văn bản cần so sánh
            string userPrompt = $@"Please analyze the semantic similarity between the following two submissions:

=== BÀI NỘP A ===
{textA}

=== BÀI NỘP B ===
{textB}

Please provide a detailed analysis report in Vietnamese that includes:
1. Qualitative assessment of similarity level (Cao/Trung bình/Thấp)
2. Specific list of similar paragraphs/sentence structures/core ideas
3. Comments on the logical structure of the content
4. Overall conclusion about potential plagiarism";

            // Tạo payload JSON theo định dạng của Gemini API
            // Gemini API sử dụng định dạng với systemInstruction và contents
            var requestPayload = new
            {
                systemInstruction = new
                {
                    parts = new[]
                    {
                        new { text = systemInstruction }
                    }
                },
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = userPrompt }
                        }
                    }
                }
            };

            // Chuyển đổi payload thành JSON string
            // Lưu ý: Gemini API yêu cầu property names theo camelCase
            string jsonPayload = JsonSerializer.Serialize(requestPayload, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
                WriteIndented = false
            });

            // Tạo HTTP request message
            var request = new HttpRequestMessage(HttpMethod.Post, $"{_geminiApiUrl}?key={_geminiApiKey}")
            {
                Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
            };

            // Gửi request và nhận response
            HttpResponseMessage response = await _httpClient.SendAsync(request);
            response.EnsureSuccessStatusCode();

            string responseContent = await response.Content.ReadAsStringAsync();
            _logger.LogInformation("Đã nhận phản hồi từ Gemini API");

            // Parse JSON response từ Gemini API
            using JsonDocument jsonDoc = JsonDocument.Parse(responseContent);
            JsonElement root = jsonDoc.RootElement;

            // Trích xuất nội dung từ response
            string? reportText = null;
            if (root.TryGetProperty("candidates", out JsonElement candidates) && 
                candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out JsonElement content) &&
                    content.TryGetProperty("parts", out JsonElement parts) &&
                    parts.GetArrayLength() > 0)
                {
                    var firstPart = parts[0];
                    if (firstPart.TryGetProperty("text", out JsonElement text))
                    {
                        reportText = text.GetString();
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(reportText))
            {
                throw new Exception("Không thể trích xuất nội dung từ phản hồi của Gemini API");
            }

            // reportText đã được kiểm tra null ở trên, nên có thể sử dụng an toàn
            string finalReportText = reportText;

            // Phân tích reportText để trích xuất mức độ trùng lặp
            string similarityLevel = ExtractSimilarityLevel(finalReportText);

            return new SimilarityReport
            {
                ReportText = finalReportText,
                SimilarityLevel = similarityLevel,
                GeneratedAt = DateTime.UtcNow
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Lỗi HTTP khi gọi Gemini API");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi kiểm tra mức độ trùng lặp ngữ nghĩa");
            throw;
        }
    }

    /// <summary>
    /// Phương thức trích xuất mức độ trùng lặp từ báo cáo văn bản
    /// </summary>
    private string ExtractSimilarityLevel(string reportText)
    {
        string lowerText = reportText.ToLower();
        
        if (lowerText.Contains("cao") || lowerText.Contains("high") || lowerText.Contains("rất cao"))
            return "Cao";
        
        if (lowerText.Contains("trung bình") || lowerText.Contains("medium") || lowerText.Contains("moderate"))
            return "Trung bình";
        
        if (lowerText.Contains("thấp") || lowerText.Contains("low") || lowerText.Contains("minimal"))
            return "Thấp";
        
        return "Không xác định";
    }
}

/// <summary>
/// Kết quả trích xuất từ tệp Word
/// </summary>
public class ExtractionResult
{
    /// <summary>
    /// Văn bản đã trích xuất từ tệp Word
    /// </summary>
    public string ExtractedText { get; set; } = string.Empty;

    /// <summary>
    /// Danh sách đường dẫn đến các hình ảnh đã được lưu
    /// </summary>
    public List<string> ExtractedImagePaths { get; set; } = new();
}

/// <summary>
/// Báo cáo về mức độ trùng lặp ngữ nghĩa
/// </summary>
public class SimilarityReport
{
    /// <summary>
    /// Nội dung báo cáo chi tiết từ Gemini API
    /// </summary>
    public string ReportText { get; set; } = string.Empty;

    /// <summary>
    /// Mức độ trùng lặp (Cao/Trung bình/Thấp)
    /// </summary>
    public string SimilarityLevel { get; set; } = string.Empty;

    /// <summary>
    /// Thời điểm tạo báo cáo
    /// </summary>
    public DateTime GeneratedAt { get; set; }
}

