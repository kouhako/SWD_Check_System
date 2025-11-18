namespace SWDAnalysisTool.Services;

/// <summary>
/// Lưu trữ các đường dẫn đã được resolve cho quá trình xử lý submissions.
/// </summary>
public class ProcessingPaths
{
    public string ImagesOutputPath { get; init; } = "ExtractedImages";
    public string ExtractedSolutionsPath { get; init; } = "ExtractedSolutions";
    public string StudentSolutionsPath { get; init; } = "Student_Solutions";
}

