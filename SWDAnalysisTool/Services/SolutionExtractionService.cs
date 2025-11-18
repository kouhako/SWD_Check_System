using System.IO.Compression;

namespace SWDAnalysisTool.Services;

/// <summary>
/// Tự động giải nén bài làm từ thư mục Student_Solutions sang ExtractedSolutions khi cần.
/// </summary>
public class SolutionExtractionService
{
    private readonly string _studentSolutionsPath;
    private readonly string _extractedSolutionsPath;
    private readonly ILogger<SolutionExtractionService> _logger;
    private bool _hasAttemptedExtraction;

    public SolutionExtractionService(
        string studentSolutionsPath,
        string extractedSolutionsPath,
        ILogger<SolutionExtractionService> logger)
    {
        _studentSolutionsPath = studentSolutionsPath;
        _extractedSolutionsPath = extractedSolutionsPath;
        _logger = logger;
    }

    /// <summary>
    /// Đảm bảo thư mục ExtractedSolutions đã có dữ liệu để xử lý. Nếu chưa có, tiến hành giải nén.
    /// </summary>
    public async Task EnsureExtractedSolutionsAsync()
    {
        if (HasExtractedData())
        {
            _logger.LogInformation("Đã có dữ liệu trong ExtractedSolutions, bỏ qua bước giải nén.");
            return;
        }

        if (_hasAttemptedExtraction)
        {
            _logger.LogInformation("Đã thử giải nén trước đó nhưng không thành công. Bỏ qua để tránh lặp vô hạn.");
            return;
        }

        if (!Directory.Exists(_studentSolutionsPath))
        {
            _logger.LogWarning("Không tìm thấy thư mục Student_Solutions tại: {Path}", _studentSolutionsPath);
            return;
        }

        _logger.LogInformation("Chưa có dữ liệu giải nén. Bắt đầu giải nén từ: {Source}", _studentSolutionsPath);
        _hasAttemptedExtraction = true;

        await Task.Run(() =>
        {
            Directory.CreateDirectory(_extractedSolutionsPath);

            var studentFolders = Directory.GetDirectories(_studentSolutionsPath);
            _logger.LogInformation("Tìm thấy {Count} thư mục học viên để giải nén.", studentFolders.Length);

            int successCount = 0;
            int failCount = 0;
            int skipCount = 0;

            foreach (var studentFolder in studentFolders)
            {
                var studentId = Path.GetFileName(studentFolder);
                try
                {
                    if (StudentAlreadyExtracted(studentId))
                    {
                        _logger.LogDebug("Bỏ qua {StudentId} vì đã có dữ liệu.", studentId);
                        skipCount++;
                        continue;
                    }

                    ExtractStudentFolder(studentFolder, studentId);
                    successCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi giải nén bài làm của {StudentId}", studentId);
                    failCount++;
                }
            }

            _logger.LogInformation("Giải nén hoàn tất. Thành công: {Success}, bỏ qua: {Skip}, thất bại: {Fail}",
                successCount, skipCount, failCount);
        });

        if (!HasExtractedData())
        {
            _logger.LogWarning("Sau khi giải nén vẫn không tìm thấy file .docx nào trong ExtractedSolutions.");
        }
    }

    public string? GetDocxFilePath(string studentId)
    {
        if (string.IsNullOrWhiteSpace(studentId))
        {
            return null;
        }

        var studentFolder = Path.Combine(_extractedSolutionsPath, studentId);
        if (!Directory.Exists(studentFolder))
        {
            return null;
        }

        return Directory.GetFiles(studentFolder, "*.docx", SearchOption.AllDirectories)
            .OrderBy(f => f)
            .FirstOrDefault();
    }

    private bool HasExtractedData()
    {
        return Directory.Exists(_extractedSolutionsPath) &&
               Directory.EnumerateFiles(_extractedSolutionsPath, "*.docx", SearchOption.AllDirectories).Any();
    }

    private bool StudentAlreadyExtracted(string studentId)
    {
        var studentFolder = Path.Combine(_extractedSolutionsPath, studentId);
        return Directory.Exists(studentFolder) &&
               Directory.EnumerateFiles(studentFolder, "*.docx", SearchOption.AllDirectories).Any();
    }

    private void ExtractStudentFolder(string studentFolder, string studentId)
    {
        var subFolders = Directory.GetDirectories(studentFolder);
        if (subFolders.Length == 0)
        {
            _logger.LogWarning("Không tìm thấy thư mục con trong {StudentId}, bỏ qua.", studentId);
            return;
        }

        var studentOutputPath = Path.Combine(_extractedSolutionsPath, studentId);
        Directory.CreateDirectory(studentOutputPath);

        bool extractedAny = false;

        foreach (var subFolder in subFolders)
        {
            var solutionZip = Path.Combine(subFolder, "solution.zip");
            if (!File.Exists(solutionZip))
            {
                _logger.LogDebug("Không tìm thấy solution.zip tại {Path}, bỏ qua.", solutionZip);
                continue;
            }

            ZipFile.ExtractToDirectory(solutionZip, studentOutputPath, overwriteFiles: true);
            extractedAny = true;
            _logger.LogInformation("Đã giải nén solution.zip cho {StudentId}", studentId);
        }

        if (!extractedAny)
        {
            _logger.LogWarning("Không giải nén được file nào cho {StudentId}", studentId);
        }
    }
}

