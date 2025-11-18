using System.Collections.Generic;
using System.Linq;
using Microsoft.Extensions.FileProviders;
using SWDAnalysisTool.Services;

var builder = WebApplication.CreateBuilder(args);
var environment = builder.Environment;

// Thêm services vào container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder.Services.AddSingleton(provider =>
{
    var configuration = provider.GetRequiredService<IConfiguration>();
    var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("PathResolver");
    var contentRoot = environment.ContentRootPath;

    var imagesOutputPath = ResolveFullPath(configuration["Settings:ImagesOutputPath"] ?? "ExtractedImages", contentRoot);
    if (!Directory.Exists(imagesOutputPath))
    {
        Directory.CreateDirectory(imagesOutputPath);
        logger.LogInformation("Đã tạo thư mục lưu ảnh tại {Path}", imagesOutputPath);
    }

    var extractedSolutionsPath = ResolvePathWithFallbacks(
        configuration["Settings:ExtractedSolutionsPath"],
        contentRoot,
        "../SWD392_SU25_PE_2ndFE_Block10w (2)/ExtractedSolutions",
        "../../SWD392_SU25_PE_2ndFE_Block10w (2)/ExtractedSolutions",
        "../ExtractedSolutions");

    if (!Directory.Exists(extractedSolutionsPath))
    {
        logger.LogWarning("Không tìm thấy ExtractedSolutions tại {Path}", extractedSolutionsPath);
    }

    var studentSolutionsPath = ResolvePathWithFallbacks(
        configuration["Settings:StudentSolutionsPath"],
        contentRoot,
        "../SWD392_SU25_PE_2ndFE_Block10w (2)/Student_Solutions",
        "../../SWD392_SU25_PE_2ndFE_Block10w (2)/Student_Solutions",
        "../Student_Solutions");

    if (!Directory.Exists(studentSolutionsPath))
    {
        logger.LogWarning("Không tìm thấy Student_Solutions tại {Path}", studentSolutionsPath);
    }

    return new ProcessingPaths
    {
        ImagesOutputPath = imagesOutputPath,
        ExtractedSolutionsPath = extractedSolutionsPath,
        StudentSolutionsPath = studentSolutionsPath
    };
});

// Đăng ký HttpClient cho các services
builder.Services.AddHttpClient<SubmissionProcessorService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(5); // Timeout 5 phút cho các request dài
});

builder.Services.AddHttpClient<FileSearchService>(client =>
{
    client.Timeout = TimeSpan.FromMinutes(10); // Timeout 10 phút cho File Search operations
});

// Đăng ký SubmissionProcessorService với các tham số cấu hình
builder.Services.AddSingleton<SubmissionProcessorService>(serviceProvider =>
{
    var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient(nameof(SubmissionProcessorService));
    var logger = serviceProvider.GetRequiredService<ILogger<SubmissionProcessorService>>();
    var paths = serviceProvider.GetRequiredService<ProcessingPaths>();

    // Lấy cấu hình từ appsettings.json hoặc biến môi trường
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var geminiApiKey = configuration["Settings:GeminiApiKey"] ?? throw new InvalidOperationException("GeminiApiKey phải được cấu hình trong appsettings.json hoặc biến môi trường");
    
    return new SubmissionProcessorService(
        httpClient,
        logger,
        paths.ImagesOutputPath,
        geminiApiKey
    );
});

// Đăng ký FileSearchService
builder.Services.AddSingleton<FileSearchService>(serviceProvider =>
{
    var httpClientFactory = serviceProvider.GetRequiredService<IHttpClientFactory>();
    var httpClient = httpClientFactory.CreateClient(nameof(FileSearchService));
    var logger = serviceProvider.GetRequiredService<ILogger<FileSearchService>>();
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var geminiApiKey = configuration["Settings:GeminiApiKey"] ?? throw new InvalidOperationException("GeminiApiKey phải được cấu hình");
    
    return new FileSearchService(httpClient, logger, geminiApiKey);
});

// Đăng ký SimilarityCalculator
builder.Services.AddSingleton<SimilarityCalculator>(serviceProvider =>
{
    var logger = serviceProvider.GetRequiredService<ILogger<SimilarityCalculator>>();
    return new SimilarityCalculator(logger);
});

// Đăng ký SolutionExtractionService
builder.Services.AddSingleton<SolutionExtractionService>(serviceProvider =>
{
    var logger = serviceProvider.GetRequiredService<ILogger<SolutionExtractionService>>();
    var paths = serviceProvider.GetRequiredService<ProcessingPaths>();

    return new SolutionExtractionService(
        paths.StudentSolutionsPath,
        paths.ExtractedSolutionsPath,
        logger);
});

// Đăng ký BatchProcessingService
builder.Services.AddSingleton<BatchProcessingService>(serviceProvider =>
{
    var submissionProcessor = serviceProvider.GetRequiredService<SubmissionProcessorService>();
    var fileSearchService = serviceProvider.GetRequiredService<FileSearchService>();
    var similarityCalculator = serviceProvider.GetRequiredService<SimilarityCalculator>();
    var solutionExtractionService = serviceProvider.GetRequiredService<SolutionExtractionService>();
    var logger = serviceProvider.GetRequiredService<ILogger<BatchProcessingService>>();
    var configuration = serviceProvider.GetRequiredService<IConfiguration>();
    var paths = serviceProvider.GetRequiredService<ProcessingPaths>();

    var maxSubmissions = int.Parse(configuration["Settings:MaxSubmissions"] ?? "50");
    
    return new BatchProcessingService(
        submissionProcessor,
        fileSearchService,
        similarityCalculator,
        solutionExtractionService,
        logger,
        paths.ExtractedSolutionsPath,
        maxSubmissions
    );
});

var app = builder.Build();

// Cấu hình HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseDefaultFiles();
app.UseStaticFiles();

// Phục vụ thư mục chứa hình ảnh đã trích xuất để UI có thể truy cập
var processingPaths = app.Services.GetRequiredService<ProcessingPaths>();
var imagesPath = processingPaths.ImagesOutputPath;

if (Directory.Exists(imagesPath))
{
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(imagesPath),
        RequestPath = "/extracted-images"
    });
}
else
{
    app.Logger.LogWarning("Không tìm thấy thư mục hình ảnh tại: {ImagesPath}", imagesPath);
}

app.UseAuthorization();
app.MapControllers();

app.Run();

static string ResolveFullPath(string relativePath, string contentRootPath)
{
    return Path.IsPathRooted(relativePath)
        ? relativePath
        : Path.GetFullPath(Path.Combine(contentRootPath, relativePath));
}

static string ResolvePathWithFallbacks(string? configuredPath, string contentRootPath, params string[] fallbackRelativePaths)
{
    var candidates = new List<string>();
    if (!string.IsNullOrWhiteSpace(configuredPath))
    {
        candidates.Add(configuredPath);
    }

    candidates.AddRange(fallbackRelativePaths.Where(p => !string.IsNullOrWhiteSpace(p)));

    foreach (var candidate in candidates)
    {
        var fullPath = ResolveFullPath(candidate, contentRootPath);
        if (Directory.Exists(fullPath))
        {
            return fullPath;
        }
    }

    var firstCandidate = candidates.FirstOrDefault() ?? fallbackRelativePaths.FirstOrDefault() ?? "ExtractedSolutions";
    return ResolveFullPath(firstCandidate, contentRootPath);
}

