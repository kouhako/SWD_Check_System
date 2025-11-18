using Microsoft.AspNetCore.Mvc;
using SWDAnalysisTool.Services;

namespace SWDAnalysisTool.Controllers;

[ApiController]
[Route("api/[controller]")]
public class BatchController : ControllerBase
{
    private readonly BatchProcessingService _batchProcessingService;
    private readonly ILogger<BatchController> _logger;

    public BatchController(
        BatchProcessingService batchProcessingService,
        ILogger<BatchController> logger)
    {
        _batchProcessingService = batchProcessingService;
        _logger = logger;
    }

    /// <summary>
    /// Scan toàn bộ bài làm - endpoint chính
    /// </summary>
    [HttpPost("scan-all")]
    public async Task<IActionResult> ScanAll()
    {
        try
        {
            // Tạo job ID
            string jobId = Guid.NewGuid().ToString();

            _logger.LogInformation("Bắt đầu scan toàn bộ bài làm. Job ID: {JobId}", jobId);

            // Chạy scan trong background (fire and forget)
            // Trong production, nên sử dụng background job service như Hangfire
            _ = Task.Run(async () =>
            {
                try
                {
                    await _batchProcessingService.ScanAllSubmissionsAsync(jobId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Lỗi khi chạy background scan. Job ID: {JobId}", jobId);
                }
            });

            return Accepted(new
            {
                jobId = jobId,
                message = "Đã bắt đầu scan toàn bộ bài làm",
                statusUrl = $"/api/batch/status/{jobId}"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi bắt đầu scan toàn bộ");
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy trạng thái của job scan
    /// </summary>
    [HttpGet("status/{jobId}")]
    public IActionResult GetStatus(string jobId)
    {
        try
        {
            var jobStatus = _batchProcessingService.GetJobStatus(jobId);

            if (jobStatus == null)
            {
                return NotFound(new { error = $"Không tìm thấy job với ID: {jobId}" });
            }

            return Ok(jobStatus);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy trạng thái job: {JobId}", jobId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy báo cáo của job đã hoàn thành
    /// </summary>
    [HttpGet("report/{jobId}")]
    public IActionResult GetReport(string jobId)
    {
        try
        {
            var jobStatus = _batchProcessingService.GetJobStatus(jobId);

            if (jobStatus == null)
            {
                return NotFound(new { error = $"Không tìm thấy job với ID: {jobId}" });
            }

            if (jobStatus.Status != "Completed")
            {
                return BadRequest(new { error = $"Job chưa hoàn thành. Status: {jobStatus.Status}" });
            }

            if (jobStatus.Report == null)
            {
                return NotFound(new { error = "Báo cáo chưa được tạo" });
            }

            return Ok(jobStatus.Report);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy báo cáo job: {JobId}", jobId);
            return StatusCode(500, new { error = ex.Message });
        }
    }

    /// <summary>
    /// Lấy tất cả jobs
    /// </summary>
    [HttpGet("jobs")]
    public IActionResult GetAllJobs()
    {
        try
        {
            var jobs = _batchProcessingService.GetAllJobs();
            return Ok(new { jobs, count = jobs.Count });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi lấy danh sách jobs");
            return StatusCode(500, new { error = ex.Message });
        }
    }
}

