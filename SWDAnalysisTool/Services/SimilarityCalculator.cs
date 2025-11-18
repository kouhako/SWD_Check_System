using System.Text;
using System.Text.RegularExpressions;

namespace SWDAnalysisTool.Services;

/// <summary>
/// Service tính toán mức độ tương đồng giữa các bài làm
/// </summary>
public class SimilarityCalculator
{
    private readonly ILogger<SimilarityCalculator> _logger;

    public SimilarityCalculator(ILogger<SimilarityCalculator> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Tính phần trăm giống nhau giữa hai đoạn text
    /// </summary>
    public double CalculateSimilarityPercentage(string textA, string textB)
    {
        if (string.IsNullOrWhiteSpace(textA) || string.IsNullOrWhiteSpace(textB))
        {
            return 0.0;
        }

        // Normalize text
        string normalizedA = NormalizeText(textA);
        string normalizedB = NormalizeText(textB);

        // Tính similarity sử dụng Jaccard similarity và n-gram
        double jaccardSimilarity = CalculateJaccardSimilarity(normalizedA, normalizedB);
        double ngramSimilarity = CalculateNgramSimilarity(normalizedA, normalizedB, 3);
        
        // Kết hợp các phương pháp
        double combinedSimilarity = (jaccardSimilarity * 0.4 + ngramSimilarity * 0.6) * 100;

        _logger.LogDebug("Tính similarity: Jaccard={Jaccard:F2}, Ngram={Ngram:F2}, Combined={Combined:F2}%", 
            jaccardSimilarity * 100, ngramSimilarity * 100, combinedSimilarity);

        return Math.Round(combinedSimilarity, 2);
    }

    /// <summary>
    /// Trích xuất các đoạn text trùng lặp giữa hai bài làm
    /// </summary>
    public List<SimilarTextSegment> ExtractSimilarTextSegments(string textA, string textB, double minSimilarity = 0.7)
    {
        var similarSegments = new List<SimilarTextSegment>();

        // Chia text thành các câu
        var sentencesA = SplitIntoSentences(textA);
        var sentencesB = SplitIntoSentences(textB);

        foreach (var sentenceA in sentencesA)
        {
            if (string.IsNullOrWhiteSpace(sentenceA) || sentenceA.Length < 20)
                continue;

            foreach (var sentenceB in sentencesB)
            {
                if (string.IsNullOrWhiteSpace(sentenceB) || sentenceB.Length < 20)
                    continue;

                double similarity = CalculateSimilarityPercentage(sentenceA, sentenceB) / 100.0;

                if (similarity >= minSimilarity)
                {
                    similarSegments.Add(new SimilarTextSegment
                    {
                        TextFromA = sentenceA.Trim(),
                        TextFromB = sentenceB.Trim(),
                        SimilarityScore = similarity
                    });
                }
            }
        }

        // Loại bỏ duplicates và sắp xếp theo similarity
        similarSegments = similarSegments
            .GroupBy(s => s.TextFromA)
            .Select(g => g.OrderByDescending(s => s.SimilarityScore).First())
            .OrderByDescending(s => s.SimilarityScore)
            .ToList();

        _logger.LogInformation("Trích xuất được {Count} đoạn text tương tự", similarSegments.Count);

        return similarSegments;
    }

    /// <summary>
    /// Tạo ma trận similarity cho tất cả các bài làm
    /// </summary>
    public SimilarityMatrix GenerateSimilarityMatrix(Dictionary<string, string> submissions)
    {
        var matrix = new SimilarityMatrix
        {
            SubmissionIds = submissions.Keys.ToList(),
            SimilarityScores = new Dictionary<string, Dictionary<string, double>>()
        };

        var submissionIds = submissions.Keys.ToList();
        int totalComparisons = submissionIds.Count * (submissionIds.Count - 1) / 2;
        int currentComparison = 0;

        _logger.LogInformation("Bắt đầu tạo ma trận similarity cho {Count} bài làm ({Total} so sánh)", 
            submissionIds.Count, totalComparisons);

        foreach (var idA in submissionIds)
        {
            matrix.SimilarityScores[idA] = new Dictionary<string, double>();

            foreach (var idB in submissionIds)
            {
                if (idA == idB)
                {
                    matrix.SimilarityScores[idA][idB] = 100.0; // Tự so sánh = 100%
                }
                else if (matrix.SimilarityScores.ContainsKey(idB) && 
                         matrix.SimilarityScores[idB].ContainsKey(idA))
                {
                    // Đối xứng: A-B = B-A
                    matrix.SimilarityScores[idA][idB] = matrix.SimilarityScores[idB][idA];
                }
                else
                {
                    double similarity = CalculateSimilarityPercentage(submissions[idA], submissions[idB]);
                    matrix.SimilarityScores[idA][idB] = similarity;
                    
                    currentComparison++;
                    if (currentComparison % 10 == 0)
                    {
                        _logger.LogInformation("Đã hoàn thành {Current}/{Total} so sánh ({Percent:F1}%)", 
                            currentComparison, totalComparisons, (currentComparison * 100.0 / totalComparisons));
                    }
                }
            }
        }

        _logger.LogInformation("Hoàn thành tạo ma trận similarity");

        return matrix;
    }

    /// <summary>
    /// Lấy top N cặp bài làm trùng lặp nhất
    /// </summary>
    public List<SimilarityPair> GetTopSimilarPairs(SimilarityMatrix matrix, int topN = 10)
    {
        var pairs = new List<SimilarityPair>();

        foreach (var idA in matrix.SubmissionIds)
        {
            foreach (var idB in matrix.SubmissionIds)
            {
                if (idA.CompareTo(idB) < 0) // Chỉ lấy một nửa ma trận (tránh duplicate)
                {
                    double similarity = matrix.SimilarityScores[idA][idB];
                    pairs.Add(new SimilarityPair
                    {
                        SubmissionIdA = idA,
                        SubmissionIdB = idB,
                        SimilarityPercentage = similarity
                    });
                }
            }
        }

        return pairs
            .OrderByDescending(p => p.SimilarityPercentage)
            .Take(topN)
            .ToList();
    }

    #region Private Helper Methods

    private string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return string.Empty;

        // Chuyển thành chữ thường
        text = text.ToLowerInvariant();

        // Loại bỏ các ký tự đặc biệt, chỉ giữ chữ, số và khoảng trắng
        text = Regex.Replace(text, @"[^\w\s]", " ");

        // Loại bỏ khoảng trắng thừa
        text = Regex.Replace(text, @"\s+", " ");

        return text.Trim();
    }

    private double CalculateJaccardSimilarity(string textA, string textB)
    {
        var wordsA = new HashSet<string>(textA.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        var wordsB = new HashSet<string>(textB.Split(' ', StringSplitOptions.RemoveEmptyEntries));

        if (wordsA.Count == 0 && wordsB.Count == 0)
            return 1.0;

        if (wordsA.Count == 0 || wordsB.Count == 0)
            return 0.0;

        var intersection = wordsA.Intersect(wordsB).Count();
        var union = wordsA.Union(wordsB).Count();

        return union > 0 ? (double)intersection / union : 0.0;
    }

    private double CalculateNgramSimilarity(string textA, string textB, int n)
    {
        var ngramsA = GetNgrams(textA, n);
        var ngramsB = GetNgrams(textB, n);

        if (ngramsA.Count == 0 && ngramsB.Count == 0)
            return 1.0;

        if (ngramsA.Count == 0 || ngramsB.Count == 0)
            return 0.0;

        var intersection = ngramsA.Intersect(ngramsB).Count();
        var union = ngramsA.Union(ngramsB).Count();

        return union > 0 ? (double)intersection / union : 0.0;
    }

    private HashSet<string> GetNgrams(string text, int n)
    {
        var ngrams = new HashSet<string>();
        
        if (text.Length < n)
        {
            ngrams.Add(text);
            return ngrams;
        }

        for (int i = 0; i <= text.Length - n; i++)
        {
            ngrams.Add(text.Substring(i, n));
        }

        return ngrams;
    }

    private List<string> SplitIntoSentences(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return new List<string>();

        // Chia text thành câu dựa trên dấu chấm, chấm hỏi, chấm than
        var sentences = Regex.Split(text, @"[.!?]+\s*")
            .Where(s => !string.IsNullOrWhiteSpace(s) && s.Length > 10)
            .ToList();

        return sentences;
    }

    #endregion
}

/// <summary>
/// Ma trận similarity
/// </summary>
public class SimilarityMatrix
{
    public List<string> SubmissionIds { get; set; } = new();
    public Dictionary<string, Dictionary<string, double>> SimilarityScores { get; set; } = new();
}

/// <summary>
/// Đoạn text tương tự
/// </summary>
public class SimilarTextSegment
{
    public string TextFromA { get; set; } = string.Empty;
    public string TextFromB { get; set; } = string.Empty;
    public double SimilarityScore { get; set; }
}

/// <summary>
/// Cặp bài làm tương tự
/// </summary>
public class SimilarityPair
{
    public string SubmissionIdA { get; set; } = string.Empty;
    public string SubmissionIdB { get; set; } = string.Empty;
    public double SimilarityPercentage { get; set; }
}

