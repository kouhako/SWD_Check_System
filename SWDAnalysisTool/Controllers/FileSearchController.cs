using Microsoft.AspNetCore.Mvc;
using SWDAnalysisTool.Services;

namespace SWDAnalysisTool.Controllers;

[ApiController]
[Route("api/[controller]")]
public class FileSearchController : ControllerBase
{
    private readonly FileSearchService _fileSearchService;
    private readonly ILogger<FileSearchController> _logger;

    public FileSearchController(
        FileSearchService fileSearchService,
        ILogger<FileSearchController> logger)
    {
        _fileSearchService = fileSearchService;
        _logger = logger;
    }

    /// <summary>
    /// Tạo File Search Store mới
    /// </summary>
    [HttpPost("create-store")]
    public async Task<IActionResult> CreateStore([FromBody] CreateStoreRequest request)
    {
        try
        {
            string storeName = await _fileSearchService.CreateFileSearchStoreAsync(request.DisplayName);
            return Ok(new { storeName, message = "File Search Store đã được tạo thành công" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tạo File Search Store");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Upload một bài làm vào File Search Store
    /// </summary>
    [HttpPost("upload")]
    public async Task<IActionResult> UploadSubmission([FromBody] UploadSubmissionRequest request)
    {
        try
        {
            string fileUri = await _fileSearchService.UploadTextFileAsync(
                request.TextContent,
                request.FileName,
                request.SubmissionId,
                request.StoreName);

            return Ok(new { fileUri, message = "Upload thành công" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi upload submission");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Tìm các bài làm tương tự
    /// </summary>
    [HttpPost("find-similar")]
    public async Task<IActionResult> FindSimilar([FromBody] FindSimilarRequest request)
    {
        try
        {
            var similarSubmissions = await _fileSearchService.FindSimilarSubmissionsAsync(
                request.QueryText,
                request.TopN,
                request.StoreName);

            return Ok(new
            {
                query = request.QueryText,
                results = similarSubmissions,
                count = similarSubmissions.Count
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tìm bài làm tương tự");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Tìm kiếm từ khóa trong tất cả bài làm
    /// </summary>
    [HttpPost("search-keyword")]
    public async Task<IActionResult> SearchByKeyword([FromBody] KeywordSearchRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Keyword))
            {
                return BadRequest(new { error = "Từ khóa không được để trống" });
            }

            var results = await _fileSearchService.SearchByKeywordAsync(
                request.Keyword,
                request.StoreName);

            return Ok(new
            {
                keyword = request.Keyword,
                results = results,
                count = results.Count,
                submissions = results.Select(r => r.SubmissionId).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tìm kiếm từ khóa: {Keyword}", request.Keyword);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy thông tin File Search Store hiện tại
    /// </summary>
    [HttpGet("store-info")]
    public IActionResult GetStoreInfo()
    {
        try
        {
            string? storeName = _fileSearchService.GetFileSearchStoreName();
            return Ok(new { storeName, hasStore = !string.IsNullOrEmpty(storeName) });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy thông tin store");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

public class CreateStoreRequest
{
    public string DisplayName { get; set; } = "SWD Submissions Store";
}

public class UploadSubmissionRequest
{
    public string TextContent { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string SubmissionId { get; set; } = string.Empty;
    public string? StoreName { get; set; }
}

public class FindSimilarRequest
{
    public string QueryText { get; set; } = string.Empty;
    public int TopN { get; set; } = 10;
    public string? StoreName { get; set; }
}

public class KeywordSearchRequest
{
    public string Keyword { get; set; } = string.Empty;
    public string? StoreName { get; set; }
}

