using System.IO.Compression;
using Microsoft.AspNetCore.Mvc;
using SWDAnalysisTool.Services;

namespace SWDAnalysisTool.Controllers;

[ApiController]
[Route("api/[controller]")]
public class SubmissionController : ControllerBase
{
    private readonly SubmissionProcessorService _submissionProcessor;
    private readonly SolutionExtractionService _solutionExtractionService;
    private readonly ILogger<SubmissionController> _logger;

    public SubmissionController(
        SubmissionProcessorService submissionProcessor,
        SolutionExtractionService solutionExtractionService,
        ILogger<SubmissionController> logger)
    {
        _submissionProcessor = submissionProcessor;
        _solutionExtractionService = solutionExtractionService;
        _logger = logger;
    }

    /// <summary>
    /// Trích xuất nội dung và hình ảnh từ tệp Word
    /// </summary>
    [HttpPost("extract")]
    public IActionResult ExtractContent([FromBody] ExtractRequest request)
    {
        try
        {
            var result = _submissionProcessor.ExtractContentAndImages(request.FilePath, request.SubmissionId);
            return Ok(result);
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi trích xuất nội dung");
            return StatusCode(500, new { error = "Lỗi khi trích xuất nội dung: " + ex.Message });
        }
    }

    /// <summary>
    /// Tự động tìm và trích xuất nội dung từ thư mục đã giải nén
    /// Tự động giải nén file .zip nếu chưa có file .docx
    /// </summary>
    [HttpPost("extract-from-folder")]
    public IActionResult ExtractFromFolder([FromBody] ExtractFromFolderRequest request)
    {
        try
        {
            string folderPath = request.FolderPath;
            
            // Kiểm tra thư mục có tồn tại không
            if (!Directory.Exists(folderPath))
            {
                return NotFound(new { error = $"Không tìm thấy thư mục: {folderPath}" });
            }

            // Tìm tất cả file .docx trong thư mục (bao gồm cả thư mục con)
            var docxFiles = Directory.GetFiles(folderPath, "*.docx", SearchOption.AllDirectories);
            
            // Nếu không tìm thấy .docx, thử tìm và giải nén file .zip
            if (docxFiles.Length == 0)
            {
                _logger.LogInformation("Không tìm thấy file .docx, đang tìm file .zip để giải nén...");
                
                // Tìm file .zip trong thư mục
                var zipFiles = Directory.GetFiles(folderPath, "*.zip", SearchOption.AllDirectories);
                
                if (zipFiles.Length > 0)
                {
                    string zipFilePath = zipFiles[0];
                    _logger.LogInformation("Tìm thấy file .zip: {ZipPath}, đang giải nén...", zipFilePath);
                    
                    // Tạo thư mục đích để giải nén (cùng thư mục với file zip)
                    string extractPath = Path.Combine(Path.GetDirectoryName(zipFilePath) ?? folderPath, "extracted");
                    Directory.CreateDirectory(extractPath);
                    
                    // Giải nén file zip
                    ZipFile.ExtractToDirectory(zipFilePath, extractPath, overwriteFiles: true);
                    _logger.LogInformation("Đã giải nén vào: {ExtractPath}", extractPath);
                    
                    // Tìm lại file .docx sau khi giải nén
                    docxFiles = Directory.GetFiles(extractPath, "*.docx", SearchOption.AllDirectories);
                    
                    if (docxFiles.Length == 0)
                    {
                        return NotFound(new { 
                            error = $"Đã giải nén file .zip nhưng không tìm thấy file .docx bên trong",
                            extractedPath = extractPath
                        });
                    }
                }
                else
                {
                    return NotFound(new { 
                        error = $"Không tìm thấy file .docx hoặc .zip trong thư mục: {folderPath}",
                        folderPath = folderPath
                    });
                }
            }

            // Lấy file đầu tiên (hoặc có thể chọn file lớn nhất nếu có nhiều file)
            string docxFilePath = docxFiles[0];
            
            if (docxFiles.Length > 1)
            {
                _logger.LogWarning("Tìm thấy {Count} file .docx, sử dụng file đầu tiên: {FilePath}", docxFiles.Length, docxFilePath);
            }

            var result = _submissionProcessor.ExtractContentAndImages(docxFilePath, request.SubmissionId);
            
            return Ok(new
            {
                foundFiles = docxFiles,
                usedFile = docxFilePath,
                result = result
            });
        }
        catch (DirectoryNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (FileNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi trích xuất nội dung từ thư mục");
            return StatusCode(500, new { error = "Lỗi khi trích xuất nội dung: " + ex.Message });
        }
    }

    /// <summary>
    /// Kiểm tra mức độ trùng lặp ngữ nghĩa giữa hai bài nộp
    /// </summary>
    [HttpPost("check-similarity")]
    public async Task<IActionResult> CheckSimilarity([FromBody] SimilarityRequest request)
    {
        try
        {
            var result = await _submissionProcessor.CheckSemanticSimilarity(request.TextA, request.TextB);
            return Ok(result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Lỗi khi gọi Gemini API");
            return StatusCode(502, new { error = "Lỗi khi gọi Gemini API: " + ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi kiểm tra mức độ trùng lặp");
            return StatusCode(500, new { error = "Lỗi khi kiểm tra mức độ trùng lặp: " + ex.Message });
        }
    }

    /// <summary>
    /// So sánh hai bài làm bằng studentId (sẽ tự động trích xuất văn bản từ file gốc)
    /// </summary>
    [HttpPost("compare-students")]
    public async Task<IActionResult> CompareStudents([FromBody] CompareStudentsRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.StudentIdA) ||
            string.IsNullOrWhiteSpace(request.StudentIdB))
        {
            return BadRequest(new { error = "studentIdA và studentIdB không được để trống" });
        }

        try
        {
            await _solutionExtractionService.EnsureExtractedSolutionsAsync();

            var docA = _solutionExtractionService.GetDocxFilePath(request.StudentIdA);
            var docB = _solutionExtractionService.GetDocxFilePath(request.StudentIdB);

            if (docA == null)
            {
                return NotFound(new { error = $"Không tìm thấy file .docx cho {request.StudentIdA}" });
            }

            if (docB == null)
            {
                return NotFound(new { error = $"Không tìm thấy file .docx cho {request.StudentIdB}" });
            }

            var extractionA = _submissionProcessor.ExtractContentAndImages(docA, request.StudentIdA);
            var extractionB = _submissionProcessor.ExtractContentAndImages(docB, request.StudentIdB);

            var similarityResult = await _submissionProcessor.CheckSemanticSimilarity(
                extractionA.ExtractedText,
                extractionB.ExtractedText);

            return Ok(new
            {
                studentA = new
                {
                    id = request.StudentIdA,
                    textLength = extractionA.ExtractedText.Length,
                    imageCount = extractionA.ExtractedImagePaths.Count,
                    docxPath = docA
                },
                studentB = new
                {
                    id = request.StudentIdB,
                    textLength = extractionB.ExtractedText.Length,
                    imageCount = extractionB.ExtractedImagePaths.Count,
                    docxPath = docB
                },
                similarity = similarityResult
            });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Lỗi khi gọi Gemini API");
            return StatusCode(502, new { error = "Lỗi khi gọi Gemini API: " + ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi so sánh hai bài làm");
            return StatusCode(500, new { error = "Lỗi khi so sánh: " + ex.Message });
        }
    }
}

public class ExtractRequest
{
    public string FilePath { get; set; } = string.Empty;
    public string SubmissionId { get; set; } = string.Empty;
}

public class ExtractFromFolderRequest
{
    /// <summary>
    /// Đường dẫn đến thư mục chứa file .docx (sẽ tìm đệ quy trong tất cả thư mục con)
    /// </summary>
    public string FolderPath { get; set; } = string.Empty;
    
    /// <summary>
    /// ID của bài nộp để đặt tên file hình ảnh
    /// </summary>
    public string SubmissionId { get; set; } = string.Empty;
}

public class SimilarityRequest
{
    public string TextA { get; set; } = string.Empty;
    public string TextB { get; set; } = string.Empty;
}

public class CompareStudentsRequest
{
    public string StudentIdA { get; set; } = string.Empty;
    public string StudentIdB { get; set; } = string.Empty;
}

