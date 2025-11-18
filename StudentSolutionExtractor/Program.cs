using System.IO.Compression;

namespace StudentSolutionExtractor;

/// <summary>
/// Công cụ tự động giải nén các bài làm từ thư mục Student_Solutions
/// </summary>
class Program
{
    static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("=== CÔNG CỤ GIẢI NÉN BÀI LÀM TỰ ĐỘNG ===\n");

        // Lấy đường dẫn thư mục Student_Solutions
        string studentSolutionsPath = GetStudentSolutionsPath(args);
        
        if (!Directory.Exists(studentSolutionsPath))
        {
            Console.WriteLine($"❌ Không tìm thấy thư mục: {studentSolutionsPath}");
            Console.WriteLine("\nCách sử dụng:");
            Console.WriteLine("  StudentSolutionExtractor.exe [đường_dẫn_Student_Solutions]");
            Console.WriteLine("\nVí dụ:");
            Console.WriteLine("  StudentSolutionExtractor.exe \"SWD392_SU25_PE_2ndFE_Block10w (2)/Student_Solutions\"");
            return;
        }

        Console.WriteLine($"📁 Thư mục nguồn: {studentSolutionsPath}\n");

        // Thư mục đích để giải nén
        string outputPath = Path.Combine(Path.GetDirectoryName(studentSolutionsPath) ?? ".", "ExtractedSolutions");
        Console.WriteLine($"📂 Thư mục đích: {outputPath}\n");

        // Đếm số lượng thư mục học sinh
        var studentFolders = Directory.GetDirectories(studentSolutionsPath);
        int totalFolders = studentFolders.Length;
        int successCount = 0;
        int failCount = 0;
        int skipCount = 0;

        Console.WriteLine($"Tìm thấy {totalFolders} thư mục học sinh. Bắt đầu giải nén...\n");

        // Xử lý từng thư mục học sinh
        foreach (var studentFolder in studentFolders)
        {
            string studentId = Path.GetFileName(studentFolder);
            ProcessStudentFolder(studentFolder, studentId, outputPath, ref successCount, ref failCount, ref skipCount);
        }

        // Tóm tắt kết quả
        Console.WriteLine("\n" + new string('=', 60));
        Console.WriteLine("📊 TÓM TẮT KẾT QUẢ:");
        Console.WriteLine($"   ✅ Thành công: {successCount}");
        Console.WriteLine($"   ⚠️  Bỏ qua: {skipCount}");
        Console.WriteLine($"   ❌ Thất bại: {failCount}");
        Console.WriteLine($"   📁 Tổng cộng: {totalFolders}");
        Console.WriteLine(new string('=', 60));
        Console.WriteLine($"\n✨ Hoàn thành! Các bài làm đã được giải nén vào: {outputPath}");
    }

    /// <summary>
    /// Lấy đường dẫn thư mục Student_Solutions từ tham số dòng lệnh hoặc mặc định
    /// </summary>
    static string GetStudentSolutionsPath(string[] args)
    {
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
        {
            return args[0];
        }

        // Thử tìm thư mục Student_Solutions trong thư mục hiện tại
        string currentDir = Directory.GetCurrentDirectory();
        string defaultPath = Path.Combine(currentDir, "SWD392_SU25_PE_2ndFE_Block10w (2)", "Student_Solutions");
        
        if (Directory.Exists(defaultPath))
        {
            return defaultPath;
        }

        // Thử tìm trong thư mục cha
        string parentPath = Path.Combine(Directory.GetParent(currentDir)?.FullName ?? ".", "SWD392_SU25_PE_2ndFE_Block10w (2)", "Student_Solutions");
        if (Directory.Exists(parentPath))
        {
            return parentPath;
        }

        return defaultPath; // Trả về đường dẫn mặc định dù có tồn tại hay không
    }

    /// <summary>
    /// Xử lý một thư mục học sinh cụ thể
    /// </summary>
    static void ProcessStudentFolder(string studentFolder, string studentId, string outputPath, ref int successCount, ref int failCount, ref int skipCount)
    {
        try
        {
            // Tìm các thư mục con (thường là "0", "1", ...)
            var subFolders = Directory.GetDirectories(studentFolder);
            
            if (subFolders.Length == 0)
            {
                Console.WriteLine($"⚠️  [{studentId}] Không tìm thấy thư mục con, bỏ qua");
                skipCount++;
                return;
            }

            // Xử lý từng thư mục con
            foreach (var subFolder in subFolders)
            {
                string zipFilePath = Path.Combine(subFolder, "solution.zip");
                
                if (!File.Exists(zipFilePath))
                {
                    Console.WriteLine($"⚠️  [{studentId}] Không tìm thấy solution.zip trong {Path.GetFileName(subFolder)}, bỏ qua");
                    continue;
                }

                // Tạo thư mục đích cho học sinh này
                string studentOutputPath = Path.Combine(outputPath, studentId);
                Directory.CreateDirectory(studentOutputPath);

                // Giải nén file zip
                try
                {
                    ZipFile.ExtractToDirectory(zipFilePath, studentOutputPath, overwriteFiles: true);
                    Console.WriteLine($"✅ [{studentId}] Đã giải nén thành công");
                    successCount++;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"❌ [{studentId}] Lỗi khi giải nén: {ex.Message}");
                    failCount++;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ [{studentId}] Lỗi khi xử lý thư mục: {ex.Message}");
            failCount++;
        }
    }
}

