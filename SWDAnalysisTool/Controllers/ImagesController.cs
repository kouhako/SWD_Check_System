using Microsoft.AspNetCore.Mvc;

namespace SWDAnalysisTool.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ImagesController : ControllerBase
{
    private readonly string _imagesRoot;
    private readonly ILogger<ImagesController> _logger;

    public ImagesController(
        IConfiguration configuration,
        IWebHostEnvironment environment,
        ILogger<ImagesController> logger)
    {
        _logger = logger;

        var configuredPath = configuration["Settings:ImagesOutputPath"] ?? "ExtractedImages";
        _imagesRoot = Path.IsPathRooted(configuredPath)
            ? configuredPath
            : Path.Combine(environment.ContentRootPath, configuredPath);
    }

    /// <summary>
    /// Lấy danh sách sinh viên đã được trích xuất hình ảnh
    /// </summary>
    [HttpGet("students")]
    public IActionResult GetStudents()
    {
        if (!Directory.Exists(_imagesRoot))
        {
            _logger.LogWarning("Thư mục hình ảnh chưa tồn tại: {Path}", _imagesRoot);
            return Ok(new
            {
                students = Array.Empty<object>(),
                totalStudents = 0,
                totalImages = 0,
                imagesRoot = _imagesRoot
            });
        }

        var students = Directory.GetDirectories(_imagesRoot)
            .Select(dir => new
            {
                studentId = Path.GetFileName(dir),
                imageCount = Directory.EnumerateFiles(dir).Count(),
                folderPath = dir
            })
            .OrderBy(s => s.studentId)
            .ToList();

        var totalImages = students.Sum(s => s.imageCount);

        return Ok(new
        {
            students,
            totalStudents = students.Count,
            totalImages,
            imagesRoot = _imagesRoot,
            imageBaseUrl = "/extracted-images"
        });
    }

    /// <summary>
    /// Lấy danh sách hình ảnh của một sinh viên cụ thể
    /// </summary>
    [HttpGet("students/{studentId}")]
    public IActionResult GetStudentImages(string studentId)
    {
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return BadRequest(new { error = "studentId không được để trống" });
        }

        var studentFolder = Path.Combine(_imagesRoot, studentId);
        if (!Directory.Exists(studentFolder))
        {
            return NotFound(new { error = $"Không tìm thấy thư mục hình ảnh cho {studentId}" });
        }

        var images = Directory.GetFiles(studentFolder)
            .Select(file =>
            {
                var fileName = Path.GetFileName(file);
                return new
                {
                    fileName,
                    url = $"/extracted-images/{Uri.EscapeDataString(studentId)}/{Uri.EscapeDataString(fileName)}",
                    absolutePath = file
                };
            })
            .OrderBy(img => img.fileName)
            .ToList();

        return Ok(new
        {
            studentId,
            imageCount = images.Count,
            images
        });
    }
}

