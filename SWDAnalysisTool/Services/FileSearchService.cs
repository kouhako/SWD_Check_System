using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SWDAnalysisTool.Services;

/// <summary>
/// Service quản lý Google File Search API để xây dựng RAG system
/// </summary>
public class FileSearchService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<FileSearchService> _logger;
    private readonly string _geminiApiKey;
    private readonly string _baseUrl = "https://generativelanguage.googleapis.com/v1beta";
    private string? _fileSearchStoreName;

    public FileSearchService(
        HttpClient httpClient,
        ILogger<FileSearchService> logger,
        string geminiApiKey)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _geminiApiKey = geminiApiKey ?? throw new ArgumentNullException(nameof(geminiApiKey));
    }

    /// <summary>
    /// Tạo File Search Store mới
    /// </summary>
    public async Task<string> CreateFileSearchStoreAsync(string displayName = "SWD Submissions Store")
    {
        try
        {
            _logger.LogInformation("Đang tạo File Search Store: {DisplayName}", displayName);

            var request = new
            {
                displayName = displayName
            };

            string jsonPayload = JsonSerializer.Serialize(request);
            var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");

            var response = await _httpClient.PostAsync(
                $"{_baseUrl}/fileSearchStores?key={_geminiApiKey}",
                content);

            response.EnsureSuccessStatusCode();

            string responseContent = await response.Content.ReadAsStringAsync();
            using JsonDocument doc = JsonDocument.Parse(responseContent);
            
            string? storeName = doc.RootElement.GetProperty("name").GetString();
            if (string.IsNullOrEmpty(storeName))
            {
                throw new Exception("Không thể lấy tên File Search Store từ response");
            }

            _fileSearchStoreName = storeName;
            _logger.LogInformation("Đã tạo File Search Store: {StoreName}", storeName);

            return storeName;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tạo File Search Store");
            throw;
        }
    }

    /// <summary>
    /// Upload file text vào File Search Store
    /// </summary>
    public async Task<string> UploadTextFileAsync(string textContent, string fileName, string submissionId, string? storeName = null)
    {
        try
        {
            storeName ??= _fileSearchStoreName;
            if (string.IsNullOrEmpty(storeName))
            {
                throw new InvalidOperationException("File Search Store chưa được tạo. Gọi CreateFileSearchStoreAsync trước.");
            }

            _logger.LogInformation("Đang upload file cho submission: {SubmissionId}", submissionId);

            // Bước 1: Upload file lên Files API
            var fileRequest = new
            {
                file = new
                {
                    displayName = fileName,
                    mimeType = "text/plain"
                }
            };

            string fileJson = JsonSerializer.Serialize(fileRequest);
            var fileContent = new StringContent(fileJson, Encoding.UTF8, "application/json");

            var fileResponse = await _httpClient.PostAsync(
                $"{_baseUrl}/files?key={_geminiApiKey}",
                fileContent);

            fileResponse.EnsureSuccessStatusCode();
            string fileResponseContent = await fileResponse.Content.ReadAsStringAsync();
            
            using JsonDocument fileDoc = JsonDocument.Parse(fileResponseContent);
            string? fileUri = fileDoc.RootElement.GetProperty("file").GetProperty("uri").GetString();

            if (string.IsNullOrEmpty(fileUri))
            {
                throw new Exception("Không thể lấy file URI từ response");
            }

            // Bước 2: Upload nội dung text vào file
            var uploadContent = new StringContent(textContent, Encoding.UTF8, "text/plain");
            var uploadResponse = await _httpClient.PostAsync(
                $"{fileUri}:upload?key={_geminiApiKey}",
                uploadContent);

            uploadResponse.EnsureSuccessStatusCode();

            // Bước 3: Import file vào File Search Store
            var importRequest = new
            {
                fileSearchStore = storeName,
                file = new
                {
                    uri = fileUri,
                    displayName = fileName
                }
            };

            string importJson = JsonSerializer.Serialize(importRequest);
            var importContent = new StringContent(importJson, Encoding.UTF8, "application/json");

            var importResponse = await _httpClient.PostAsync(
                $"{_baseUrl}/fileSearchStores/{storeName}/files?key={_geminiApiKey}",
                importContent);

            importResponse.EnsureSuccessStatusCode();
            string importResponseContent = await importResponse.Content.ReadAsStringAsync();

            _logger.LogInformation("Đã upload file thành công cho submission: {SubmissionId}, File URI: {FileUri}", submissionId, fileUri);

            return fileUri;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi upload file cho submission: {SubmissionId}", submissionId);
            throw;
        }
    }

    /// <summary>
    /// Tìm các bài làm tương tự sử dụng File Search
    /// </summary>
    public async Task<List<SimilarSubmission>> FindSimilarSubmissionsAsync(string queryText, int topN = 10, string? storeName = null)
    {
        try
        {
            storeName ??= _fileSearchStoreName;
            if (string.IsNullOrEmpty(storeName))
            {
                throw new InvalidOperationException("File Search Store chưa được tạo.");
            }

            _logger.LogInformation("Đang tìm bài làm tương tự với query: {QueryText}", queryText);

            var request = new
            {
                contents = new[]
                {
                    new
                    {
                        parts = new[]
                        {
                            new { text = queryText }
                        }
                    }
                },
                tools = new[]
                {
                    new
                    {
                        fileSearch = new
                        {
                            fileSearchStoreNames = new[] { storeName }
                        }
                    }
                }
            };

            string jsonPayload = JsonSerializer.Serialize(request, new JsonSerializerOptions
            {
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            var requestContent = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(
                $"{_baseUrl}/models/gemini-2.5-flash:generateContent?key={_geminiApiKey}",
                requestContent);

            response.EnsureSuccessStatusCode();
            string responseContent = await response.Content.ReadAsStringAsync();

            // Parse response để lấy các file tương tự
            var similarSubmissions = new List<SimilarSubmission>();
            
            using JsonDocument doc = JsonDocument.Parse(responseContent);
            if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
            {
                var firstCandidate = candidates[0];
                if (firstCandidate.TryGetProperty("content", out var candidateContent) &&
                    candidateContent.TryGetProperty("parts", out var parts))
                {
                    foreach (var part in parts.EnumerateArray())
                    {
                        if (part.TryGetProperty("fileData", out var fileData))
                        {
                            // Extract file information
                            string? fileUri = fileData.TryGetProperty("fileUri", out var uri) ? uri.GetString() : null;
                            string? mimeType = fileData.TryGetProperty("mimeType", out var mime) ? mime.GetString() : null;
                            
                            if (!string.IsNullOrEmpty(fileUri))
                            {
                                similarSubmissions.Add(new SimilarSubmission
                                {
                                    FileUri = fileUri,
                                    MimeType = mimeType ?? "text/plain"
                                });
                            }
                        }
                    }
                }
            }

            _logger.LogInformation("Tìm thấy {Count} bài làm tương tự", similarSubmissions.Count);
            return similarSubmissions.Take(topN).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tìm bài làm tương tự");
            throw;
        }
    }

    /// <summary>
    /// Tìm kiếm từ khóa trong tất cả bài làm
    /// </summary>
    public async Task<List<KeywordSearchResult>> SearchByKeywordAsync(string keyword, string? storeName = null)
    {
        try
        {
            storeName ??= _fileSearchStoreName;
            if (string.IsNullOrEmpty(storeName))
            {
                throw new InvalidOperationException("File Search Store chưa được tạo.");
            }

            _logger.LogInformation("Đang tìm kiếm từ khóa: {Keyword}", keyword);

            // Sử dụng File Search để tìm các file chứa từ khóa
            var query = $"Tìm tất cả các bài làm có chứa từ khóa: {keyword}";
            var similarSubmissions = await FindSimilarSubmissionsAsync(query, 50, storeName);

            var results = new List<KeywordSearchResult>();
            
            foreach (var submission in similarSubmissions)
            {
                // Extract submission ID từ file URI hoặc display name
                string submissionId = ExtractSubmissionIdFromUri(submission.FileUri);
                
                results.Add(new KeywordSearchResult
                {
                    SubmissionId = submissionId,
                    FileUri = submission.FileUri,
                    RelevanceScore = 1.0 // File Search trả về theo thứ tự relevance
                });
            }

            _logger.LogInformation("Tìm thấy {Count} bài làm chứa từ khóa: {Keyword}", results.Count, keyword);
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi khi tìm kiếm từ khóa: {Keyword}", keyword);
            throw;
        }
    }

    /// <summary>
    /// Set File Search Store name
    /// </summary>
    public void SetFileSearchStoreName(string storeName)
    {
        _fileSearchStoreName = storeName;
    }

    /// <summary>
    /// Get File Search Store name
    /// </summary>
    public string? GetFileSearchStoreName()
    {
        return _fileSearchStoreName;
    }

    private string ExtractSubmissionIdFromUri(string fileUri)
    {
        // File URI format: files/{file_id}
        // Try to extract from URI or use a mapping
        // For now, return a simplified version
        var parts = fileUri.Split('/');
        return parts.Length > 1 ? parts[^1] : fileUri;
    }
}

/// <summary>
/// Kết quả bài làm tương tự
/// </summary>
public class SimilarSubmission
{
    public string FileUri { get; set; } = string.Empty;
    public string MimeType { get; set; } = string.Empty;
    public double? SimilarityScore { get; set; }
}

/// <summary>
/// Kết quả tìm kiếm từ khóa
/// </summary>
public class KeywordSearchResult
{
    public string SubmissionId { get; set; } = string.Empty;
    public string FileUri { get; set; } = string.Empty;
    public double RelevanceScore { get; set; }
}

