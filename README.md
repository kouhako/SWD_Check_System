# Hệ Thống Phân Tích Bài Thi Software Architecture (SWD)

> 📖 **Xem hướng dẫn đầy đủ tại:** [HUONG_DAN_DAY_DU.md](./HUONG_DAN_DAY_DU.md)

## 📋 Mô Tả Dự Án

Hệ thống này được phát triển để xử lý, phân tách nội dung và kiểm tra mức độ trùng lặp ngữ nghĩa (semantic plagiarism) cho các bài thi môn Software Architecture (SWD) được nộp dưới dạng tệp Microsoft Word (.docx).

## 🏗️ Cấu Trúc Dự Án

```
ASM_Test_V1/
├── SWDAnalysisTool/              # Dự án ASP.NET Core Web API chính
│   ├── Controllers/              # API Controllers
│   ├── Services/                 # Business Logic Services
│   ├── Program.cs               # Entry point
│   ├── appsettings.json         # Cấu hình ứng dụng
│   └── SWDAnalysisTool.csproj   # Project file
│
├── StudentSolutionExtractor/     # Công cụ giải nén bài làm tự động
│   ├── Program.cs               # Entry point
│   └── StudentSolutionExtractor.csproj
│
└── README.md                    # File hướng dẫn này
```

## 🛠️ Yêu Cầu Hệ Thống

- **.NET 8.0 SDK** hoặc cao hơn
- **Visual Studio 2022** hoặc **Visual Studio Code** (khuyến nghị)
- **Gemini API Key** (miễn phí từ Google AI Studio: https://aistudio.google.com/apikey)

## 📦 Cài Đặt và Thiết Lập

### Bước 1: Cài Đặt .NET SDK

1. Tải và cài đặt .NET 8.0 SDK từ: https://dotnet.microsoft.com/download/dotnet/8.0
2. Kiểm tra cài đặt bằng lệnh:
   ```bash
   dotnet --version
   ```

### Bước 2: Lấy Gemini API Key

1. Truy cập https://aistudio.google.com/apikey
2. Đăng nhập bằng tài khoản Google
3. Tạo API Key mới
4. Sao chép API Key để sử dụng ở bước tiếp theo

### Bước 3: Cấu Hình API Key

1. Mở file `SWDAnalysisTool/appsettings.json`
2. Thay thế `YOUR_GEMINI_API_KEY_HERE` bằng API Key của bạn:

```json
{
  "Settings": {
    "ImagesOutputPath": "ExtractedImages",
    "GeminiApiKey": "YOUR_ACTUAL_API_KEY_HERE"
  }
}
```

**Lưu ý bảo mật:** Không commit file `appsettings.json` chứa API Key thực tế vào Git. Có thể sử dụng biến môi trường hoặc User Secrets:

```bash
# Sử dụng User Secrets (khuyến nghị cho development)
dotnet user-secrets set "Settings:GeminiApiKey" "YOUR_API_KEY" --project SWDAnalysisTool
```

### Bước 4: Khôi Phục Dependencies

Mở terminal trong thư mục gốc của dự án và chạy:

```bash
dotnet restore
```

## 🚀 Sử Dụng

### 1. Giải Nén Bài Làm Tự Động

Trước khi phân tích, bạn cần giải nén các file `.zip` từ thư mục `Student_Solutions`:

```bash
# Cách 1: Sử dụng đường dẫn mặc định
cd StudentSolutionExtractor
dotnet run

# Cách 2: Chỉ định đường dẫn cụ thể
dotnet run -- "SWD392_SU25_PE_2ndFE_Block10w (2)/Student_Solutions"

# Cách 3: Build và chạy file .exe
dotnet build -c Release
cd bin/Release/net8.0
StudentSolutionExtractor.exe "đường_dẫn_đến_Student_Solutions"
```

**Kết quả:** Các bài làm sẽ được giải nén vào thư mục `ExtractedSolutions/[StudentID]/`

### 2. Chạy Web API

```bash
cd SWDAnalysisTool
dotnet run
```

API sẽ chạy tại: `https://localhost:5001` hoặc `http://localhost:5000`

### 3. Sử Dụng API Endpoints

#### 3.1. Trích Xuất Nội Dung và Hình Ảnh từ File Word

**Endpoint:** `POST /api/submission/extract`

**Request Body:**
```json
{
  "filePath": "C:\\path\\to\\submission.docx",
  "submissionId": "YenHTHSE173562"
}
```

**Response:**
```json
{
  "extractedText": "Nội dung văn bản đã trích xuất...",
  "extractedImagePaths": [
    "ExtractedImages/YenHTHSE173562_1.png",
    "ExtractedImages/YenHTHSE173562_2.jpeg"
  ]
}
```

**Ví dụ sử dụng với cURL:**
```bash
curl -X POST https://localhost:5001/api/submission/extract \
  -H "Content-Type: application/json" \
  -d "{\"filePath\":\"C:\\\\path\\\\to\\\\submission.docx\",\"submissionId\":\"YenHTHSE173562\"}"
```

#### 3.2. Kiểm Tra Mức Độ Trùng Lặp Ngữ Nghĩa

**Endpoint:** `POST /api/submission/check-similarity`

**Request Body:**
```json
{
  "textA": "Nội dung bài nộp A...",
  "textB": "Nội dung bài nộp B..."
}
```

**Response:**
```json
{
  "reportText": "Báo cáo chi tiết từ Gemini API...",
  "similarityLevel": "Cao",
  "generatedAt": "2025-01-20T10:30:00Z"
}
```

**Ví dụ sử dụng với cURL:**
```bash
curl -X POST https://localhost:5001/api/submission/check-similarity \
  -H "Content-Type: application/json" \
  -d "{\"textA\":\"Nội dung A...\",\"textB\":\"Nội dung B...\"}"
```

### 4. Sử Dụng Swagger UI (Khuyến Nghị)

Khi chạy ứng dụng ở môi trường Development, truy cập:
- Swagger UI: `https://localhost:5001/swagger`

Tại đây bạn có thể:
- Xem tất cả các API endpoints
- Test API trực tiếp từ trình duyệt
- Xem cấu trúc request/response

## 📝 Ví Dụ Sử Dụng Trong Code

### Sử dụng SubmissionProcessorService trực tiếp:

```csharp
using SWDAnalysisTool.Services;

// Trong một service hoặc controller khác
var service = serviceProvider.GetRequiredService<SubmissionProcessorService>();

// Trích xuất nội dung
var extractionResult = service.ExtractContentAndImages(
    @"C:\path\to\submission.docx",
    "YenHTHSE173562"
);

Console.WriteLine($"Văn bản: {extractionResult.ExtractedText}");
Console.WriteLine($"Số hình ảnh: {extractionResult.ExtractedImagePaths.Count}");

// Kiểm tra trùng lặp
var similarityReport = await service.CheckSemanticSimilarity(
    extractionResult.ExtractedText,
    anotherSubmissionText
);

Console.WriteLine($"Mức độ trùng lặp: {similarityReport.SimilarityLevel}");
Console.WriteLine($"Báo cáo: {similarityReport.ReportText}");
```

## 🔧 Cấu Hình Nâng Cao

### Thay Đổi Thư Mục Lưu Hình Ảnh

Trong `appsettings.json`:
```json
{
  "Settings": {
    "ImagesOutputPath": "D:\\CustomPath\\Images"
  }
}
```

### Sử Dụng Biến Môi Trường

Thay vì lưu API Key trong file, có thể sử dụng biến môi trường:

**Windows (PowerShell):**
```powershell
$env:GeminiApiKey = "YOUR_API_KEY"
```

**Linux/Mac:**
```bash
export GeminiApiKey="YOUR_API_KEY"
```

Sau đó cập nhật `Program.cs` để đọc từ biến môi trường:
```csharp
var geminiApiKey = Environment.GetEnvironmentVariable("GeminiApiKey") 
    ?? configuration["Settings:GeminiApiKey"];
```

## 🐛 Xử Lý Lỗi Thường Gặp

### Lỗi: "GeminiApiKey phải được cấu hình"

**Nguyên nhân:** API Key chưa được thiết lập đúng cách.

**Giải pháp:**
1. Kiểm tra file `appsettings.json` có chứa API Key hợp lệ
2. Hoặc sử dụng User Secrets hoặc biến môi trường

### Lỗi: "Không tìm thấy tệp"

**Nguyên nhân:** Đường dẫn file không đúng hoặc file không tồn tại.

**Giải pháp:**
1. Kiểm tra đường dẫn file có đúng không
2. Đảm bảo file có quyền đọc
3. Sử dụng đường dẫn tuyệt đối thay vì tương đối

### Lỗi: "Lỗi HTTP khi gọi Gemini API"

**Nguyên nhân:** 
- API Key không hợp lệ hoặc đã hết hạn
- Hết quota API
- Vấn đề kết nối mạng

**Giải pháp:**
1. Kiểm tra API Key tại https://aistudio.google.com/apikey
2. Kiểm tra quota sử dụng
3. Kiểm tra kết nối internet

## 📚 Tài Liệu Tham Khảo

- [Open XML SDK Documentation](https://github.com/OfficeDev/Open-XML-SDK)
- [Gemini API Documentation](https://ai.google.dev/docs)
- [ASP.NET Core Documentation](https://learn.microsoft.com/en-us/aspnet/core/)

## 📄 Giấy Phép

Dự án này được phát triển cho mục đích học tập và nghiên cứu.

## 👥 Đóng Góp

Mọi đóng góp và phản hồi đều được chào đón!

---

**Lưu ý:** Đảm bảo bạn đã đọc và hiểu các điều khoản sử dụng của Gemini API trước khi sử dụng trong môi trường production.

