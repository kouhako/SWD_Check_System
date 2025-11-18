using System.Collections.Concurrent;

namespace SWDAnalysisTool.Services;

/// <summary>
/// Service xử lý batch - scan toàn bộ bài làm với một nút nhấn
/// </summary>
public class BatchProcessingService
{
    private readonly SubmissionProcessorService _submissionProcessor;
    private readonly FileSearchService _fileSearchService;
    private readonly SimilarityCalculator _similarityCalculator;
    private readonly SolutionExtractionService _solutionExtractionService;
    private readonly ILogger<BatchProcessingService> _logger;
    private readonly string _extractedSolutionsPath;
    private readonly int _maxSubmissions;

    private readonly ConcurrentDictionary<string, BatchJobStatus> _jobs = new();

    public BatchProcessingService(
        SubmissionProcessorService submissionProcessor,
        FileSearchService fileSearchService,
        SimilarityCalculator similarityCalculator,
        SolutionExtractionService solutionExtractionService,
        ILogger<BatchProcessingService> logger,
        string extractedSolutionsPath,
        int maxSubmissions = 50)
    {
        _submissionProcessor = submissionProcessor;
        _fileSearchService = fileSearchService;
        _similarityCalculator = similarityCalculator;
        _solutionExtractionService = solutionExtractionService;
        _logger = logger;
        _extractedSolutionsPath = extractedSolutionsPath;
        _maxSubmissions = maxSubmissions;
    }

    /// <summary>
    /// Scan toàn bộ bài làm - main method
    /// </summary>
    public async Task<BatchJobStatus> ScanAllSubmissionsAsync(string jobId)
    {
        var jobStatus = new BatchJobStatus
        {
            JobId = jobId,
            Status = "Running",
            StartTime = DateTime.UtcNow,
            Progress = 0,
            TotalSteps = 6
        };

        _jobs[jobId] = jobStatus;

        try
        {
            _logger.LogInformation("Bắt đầu scan toàn bộ bài làm. Job ID: {JobId}", jobId);

            // Chuẩn bị dữ liệu (giải nén nếu cần)
            jobStatus.CurrentStep = "Đang chuẩn bị dữ liệu (giải nén)...";
            jobStatus.Progress = 10;
            await _solutionExtractionService.EnsureExtractedSolutionsAsync();

            // Bước 1: Tìm tất cả bài làm đã giải nén
            jobStatus.CurrentStep = "Đang tìm bài làm...";
            jobStatus.Progress = 20;
            var submissions = FindAllSubmissions();
            jobStatus.TotalSubmissions = submissions.Count;
            _logger.LogInformation("Tìm thấy {Count} bài làm", submissions.Count);

            if (submissions.Count == 0)
            {
                throw new Exception("Không tìm thấy bài làm nào đã được giải nén");
            }

            // Giới hạn số lượng bài làm
            if (submissions.Count > _maxSubmissions)
            {
                submissions = submissions.Take(_maxSubmissions).ToList();
                _logger.LogWarning("Giới hạn số lượng bài làm xuống {Count} (theo cấu hình)", _maxSubmissions);
            }

            // Bước 2: Trích xuất text và ảnh từ tất cả bài làm
            jobStatus.CurrentStep = "Đang trích xuất nội dung...";
            jobStatus.Progress = 30;
            var extractedData = await ExtractAllSubmissionsAsync(submissions, jobStatus);

            // Bước 3: Tạo File Search Store
            jobStatus.CurrentStep = "Đang tạo File Search Store...";
            jobStatus.Progress = 45;
            string storeName = await _fileSearchService.CreateFileSearchStoreAsync("SWD Submissions Store");
            _fileSearchService.SetFileSearchStoreName(storeName);

            // Bước 4: Upload tất cả bài làm vào File Search Store
            jobStatus.CurrentStep = "Đang upload vào File Search Store...";
            jobStatus.Progress = 50;
            await UploadToFileSearchStoreAsync(extractedData, jobStatus);

            // Bước 5: Tính toán similarity matrix
            jobStatus.CurrentStep = "Đang tính toán mức độ trùng lặp...";
            jobStatus.Progress = 70;
            var similarityMatrix = _similarityCalculator.GenerateSimilarityMatrix(
                extractedData.ToDictionary(e => e.SubmissionId, e => e.ExtractedText));

            // Bước 6: Tạo báo cáo
            jobStatus.CurrentStep = "Đang tạo báo cáo...";
            jobStatus.Progress = 90;
            var report = GenerateReport(extractedData, similarityMatrix);

            jobStatus.Status = "Completed";
            jobStatus.Progress = 100;
            jobStatus.EndTime = DateTime.UtcNow;
            jobStatus.Report = report;

            _logger.LogInformation("Hoàn thành scan toàn bộ bài làm. Job ID: {JobId}", jobId);

            return jobStatus;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi scan toàn bộ bài làm. Job ID: {JobId}", jobId);
            jobStatus.Status = "Failed";
            jobStatus.ErrorMessage = ex.Message;
            jobStatus.EndTime = DateTime.UtcNow;
            throw;
        }
    }

    /// <summary>
    /// Tìm tất cả bài làm đã được giải nén
    /// </summary>
    private List<SubmissionInfo> FindAllSubmissions()
    {
        var submissions = new List<SubmissionInfo>();

        if (!Directory.Exists(_extractedSolutionsPath))
        {
            _logger.LogWarning("Thư mục giải nén không tồn tại: {Path}", _extractedSolutionsPath);
            return submissions;
        }

        var studentFolders = Directory.GetDirectories(_extractedSolutionsPath);

        foreach (var folder in studentFolders)
        {
            string studentId = Path.GetFileName(folder);
            var docxFiles = Directory.GetFiles(folder, "*.docx", SearchOption.AllDirectories);

            if (docxFiles.Length > 0)
            {
                submissions.Add(new SubmissionInfo
                {
                    SubmissionId = studentId,
                    FilePath = docxFiles[0], // Lấy file đầu tiên
                    FolderPath = folder
                });
            }
        }

        return submissions;
    }

    /// <summary>
    /// Trích xuất nội dung từ tất cả bài làm
    /// </summary>
    private async Task<List<ExtractedSubmissionData>> ExtractAllSubmissionsAsync(
        List<SubmissionInfo> submissions, 
        BatchJobStatus jobStatus)
    {
        var extractedData = new List<ExtractedSubmissionData>();
        int total = submissions.Count;
        int current = 0;

        foreach (var submission in submissions)
        {
            try
            {
                _logger.LogInformation("Đang trích xuất bài làm: {SubmissionId} ({Current}/{Total})", 
                    submission.SubmissionId, current + 1, total);

                var result = _submissionProcessor.ExtractContentAndImages(
                    submission.FilePath, 
                    submission.SubmissionId);

                extractedData.Add(new ExtractedSubmissionData
                {
                    SubmissionId = submission.SubmissionId,
                    FilePath = submission.FilePath,
                    ExtractedText = result.ExtractedText,
                    ExtractedImagePaths = result.ExtractedImagePaths
                });

                current++;
                jobStatus.Progress = 30 + (int)((current * 15.0 / total)); // 30-45%
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi trích xuất bài làm: {SubmissionId}", submission.SubmissionId);
                // Tiếp tục với bài tiếp theo
            }
        }

        _logger.LogInformation("Đã trích xuất {Count}/{Total} bài làm", extractedData.Count, total);
        return extractedData;
    }

    /// <summary>
    /// Upload tất cả bài làm vào File Search Store
    /// </summary>
    private async Task UploadToFileSearchStoreAsync(
        List<ExtractedSubmissionData> extractedData, 
        BatchJobStatus jobStatus)
    {
        int total = extractedData.Count;
        int current = 0;

        foreach (var data in extractedData)
        {
            try
            {
                _logger.LogInformation("Đang upload bài làm vào File Search: {SubmissionId} ({Current}/{Total})", 
                    data.SubmissionId, current + 1, total);

                await _fileSearchService.UploadTextFileAsync(
                    data.ExtractedText,
                    $"{data.SubmissionId}.txt",
                    data.SubmissionId);

                current++;
                jobStatus.Progress = 50 + (int)((current * 20.0 / total)); // 50-70%
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi upload bài làm: {SubmissionId}", data.SubmissionId);
                // Tiếp tục với bài tiếp theo
            }
        }

        _logger.LogInformation("Đã upload {Count}/{Total} bài làm vào File Search Store", current, total);
    }

    /// <summary>
    /// Tạo báo cáo tổng hợp
    /// </summary>
    private BatchReport GenerateReport(
        List<ExtractedSubmissionData> extractedData, 
        SimilarityMatrix similarityMatrix)
    {
        var topPairs = _similarityCalculator.GetTopSimilarPairs(similarityMatrix, 20);

        var report = new BatchReport
        {
            TotalSubmissions = extractedData.Count,
            GeneratedAt = DateTime.UtcNow,
            SimilarityMatrix = similarityMatrix,
            TopSimilarPairs = topPairs,
            SubmissionDetails = extractedData.Select(e => new SubmissionDetail
            {
                SubmissionId = e.SubmissionId,
                TextLength = e.ExtractedText.Length,
                ImageCount = e.ExtractedImagePaths.Count,
                ImagePaths = e.ExtractedImagePaths
            }).ToList()
        };

        return report;
    }

    /// <summary>
    /// Lấy trạng thái job
    /// </summary>
    public BatchJobStatus? GetJobStatus(string jobId)
    {
        _jobs.TryGetValue(jobId, out var jobStatus);
        return jobStatus;
    }

    /// <summary>
    /// Lấy tất cả jobs
    /// </summary>
    public List<BatchJobStatus> GetAllJobs()
    {
        return _jobs.Values.ToList();
    }
}

/// <summary>
/// Thông tin bài làm
/// </summary>
public class SubmissionInfo
{
    public string SubmissionId { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string FolderPath { get; set; } = string.Empty;
}

/// <summary>
/// Dữ liệu đã trích xuất
/// </summary>
public class ExtractedSubmissionData
{
    public string SubmissionId { get; set; } = string.Empty;
    public string FilePath { get; set; } = string.Empty;
    public string ExtractedText { get; set; } = string.Empty;
    public List<string> ExtractedImagePaths { get; set; } = new();
}

/// <summary>
/// Trạng thái batch job
/// </summary>
public class BatchJobStatus
{
    public string JobId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty; // Running, Completed, Failed
    public string CurrentStep { get; set; } = string.Empty;
    public int Progress { get; set; }
    public int TotalSteps { get; set; }
    public int TotalSubmissions { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public string? ErrorMessage { get; set; }
    public BatchReport? Report { get; set; }
}

/// <summary>
/// Báo cáo batch
/// </summary>
public class BatchReport
{
    public int TotalSubmissions { get; set; }
    public DateTime GeneratedAt { get; set; }
    public SimilarityMatrix SimilarityMatrix { get; set; } = new();
    public List<SimilarityPair> TopSimilarPairs { get; set; } = new();
    public List<SubmissionDetail> SubmissionDetails { get; set; } = new();
}

/// <summary>
/// Chi tiết bài làm
/// </summary>
public class SubmissionDetail
{
    public string SubmissionId { get; set; } = string.Empty;
    public int TextLength { get; set; }
    public int ImageCount { get; set; }
    public List<string> ImagePaths { get; set; } = new();
}

