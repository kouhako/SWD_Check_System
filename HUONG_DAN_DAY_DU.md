# SWD Analysis Tool – Hướng dẫn đầy đủ

## 1. Giới thiệu

SWD Analysis Tool là bộ công cụ hỗ trợ giảng viên kiểm tra bài làm SWD/SWD392:

- Tự giải nén bài nộp (`Student_Solutions`) và trích xuất văn bản/ảnh từ `.docx`.
- Dùng Gemini để phân tích mức độ giống nhau giữa các bài.
- Tự động đẩy văn bản lên File Search Store để tìm kiếm ngữ nghĩa.
- Cung cấp dashboard cục bộ để quét, theo dõi job, xem ảnh, so sánh hai bài.

## 2. Cấu trúc dự án

```
ASM_Test_V1/
├── SWDAnalysisTool/             # ASP.NET Core 8 Web API + dashboard
│   ├── Controllers/             # Batch, Submission, FileSearch, Images
│   ├── Services/                # Trích xuất, giải nén, similarity, FileSearch
│   └── wwwroot/                 # Giao diện dashboard
├── SWD392_SU25_PE_.../          # Chứa Student_Solutions và ExtractedSolutions
└── StudentSolutionExtractor/    # Tool console giải nén thủ công (tùy chọn)
```

## 3. Yêu cầu

| Thành phần | Mục đích |
|------------|----------|
| .NET 8 SDK | Build & chạy API cục bộ |
| Gemini API Key | Gọi Gemini 2.5 Flash cho tính năng so sánh |
| Docker Desktop/Engine (tùy chọn) | Deploy container |
| Git CLI | Đẩy mã nguồn lên GitHub |

## 4. Cấu hình (`SWDAnalysisTool/appsettings.json`)

| Key | Ý nghĩa | Ghi chú |
|-----|--------|---------|
| `Settings.ImagesOutputPath` | Thư mục lưu ảnh đã trích xuất | Mặc định `ExtractedImages` |
| `Settings.ExtractedSolutionsPath` | Thư mục chứa `.docx` sau giải nén | Thường trỏ tới `SWD392.../ExtractedSolutions` |
| `Settings.StudentSolutionsPath` | Thư mục chứa zip bài làm | Thường trỏ tới `SWD392.../Student_Solutions` |
| `Settings.GeminiApiKey` | API key bắt buộc | Có thể set qua biến môi trường |
| `Settings.MaxSubmissions` | Giới hạn số bài scan | 50 (phù hợp quota free) |

> Khi chạy Docker, dùng cú pháp biến môi trường `Settings__GeminiApiKey`, `Settings__ImagesOutputPath`, v.v.

## 5. Chuẩn bị dữ liệu & chạy cục bộ

```bash
cd SWDAnalysisTool
dotnet restore
dotnet run
```

- API & UI mặc định tại `https://localhost:5001`.  
- Swagger: `https://localhost:5001/swagger`.

### 5.1 Đặt dữ liệu thế nào cho đúng?

Giả sử cấu trúc thư mục của bạn:

```
D:/
 └─ ASM_Data/
     ├─ Student_Solutions/        # Nơi chứa bài nộp .zip của sinh viên
     └─ ExtractedSolutions/       # Nơi sẽ chứa .docx sau khi giải nén
```

Hai cách dùng:

- **Chạy thẳng trong repo (không Docker)**  
  - Copy `SWD392_SU25_PE_2ndFE_Block10w (2)/Student_Solutions` sang `D:/ASM_Data/Student_Solutions`.  
  - Cập nhật `appsettings.json`:
    ```json
    "Settings": {
      "ImagesOutputPath": "ExtractedImages",
      "ExtractedSolutionsPath": "D:/ASM_Data/ExtractedSolutions",
      "StudentSolutionsPath": "D:/ASM_Data/Student_Solutions",
      "GeminiApiKey": "YOUR_KEY"
    }
    ```
  - Khi bấm “Quét toàn bộ bài làm”, hệ thống sẽ:
    - Đọc zip trong `Student_Solutions`.
    - Giải nén sang `ExtractedSolutions/{studentId}/...`.
    - Đọc `.docx` ở đó để xử lý.

- **Chạy bằng Docker**  
  - Vẫn dùng `D:/ASM_Data/...` nhưng mount vào container (phần 7 phía dưới).

### 5.2 Quy trình trên dashboard

1. **Quét toàn bộ** – bấm “Quét toàn bộ bài làm” (`POST /api/batch/scan-all`). Hệ thống sẽ:
   - Tự giải nén zip trong `Student_Solutions` nếu chưa có `.docx`.
   - Trích xuất văn bản & ảnh.
   - Upload text vào File Search Store và tính similarity matrix.

2. **Theo dõi job** – nhập Job ID:
   - Bảng “Chi tiết Job” hiển thị trạng thái, tiến độ, tổng số bài, bước hiện tại.
   - Danh sách submissions (badge) → click để đổ vào form so sánh.

3. **Xem báo cáo** – khi job hoàn tất, bấm “Lấy báo cáo”:
   - Bảng “Top Similar Pairs” hiển thị 20 cặp giống nhau nhất.
   - Nút “So sánh” tự điền `studentId` vào form Gemini.

4. **Duyệt ảnh** – panel “Danh sách ảnh” liệt kê từng `studentId` và số ảnh.
   - Chọn một sinh viên để xem gallery, ảnh được phục vụ từ `/extracted-images/{studentId}/{file}`.

5. **So sánh hai bài (Gemini)** – form “So sánh bài làm”:
   - Nhập 2 `studentId` hoặc click từ danh sách/top pairs.
   - API `POST /api/submission/compare-students` tự tìm `.docx`, trích xuất, gửi Gemini.
   - Trả về độ dài văn bản, số ảnh, `similarityLevel` và báo cáo chi tiết.

## 6. API chính & ví dụ sử dụng

| Endpoint | Mô tả |
|----------|-------|
| `POST /api/batch/scan-all` | Tạo job quét toàn bộ (giải nén + upload + similarity) |
| `GET /api/batch/status/{jobId}` | Trạng thái job, tiến độ, thống kê submissions |
| `GET /api/batch/report/{jobId}` | Báo cáo cuối (similarity matrix + top pairs) |
| `GET /api/batch/jobs` | Danh sách job gần đây |
| `POST /api/submission/compare-students` | So sánh 2 `studentId` qua Gemini |
| `POST /api/submission/check-similarity` | So sánh 2 đoạn text tùy ý |
| `POST /api/submission/extract` | Trích xuất text/ảnh từ 1 file `.docx` |
| `POST /api/submission/extract-from-folder` | Tự tìm `.docx`/zip trong một thư mục |
| `GET /api/images/students` | Danh sách sinh viên + số ảnh đã trích |
| `GET /api/images/students/{id}` | Các ảnh cụ thể của 1 sinh viên |
| `POST /api/filesearch/create-store` | Tạo File Search Store (khi cần thủ công) |
| `POST /api/filesearch/upload` | Upload nội dung text lên store |
| `POST /api/filesearch/search-keyword` | Tìm kiếm ngữ nghĩa trong store |

### 6.1 Ví dụ gọi API bằng Swagger

1. Mở `https://localhost:5001/swagger`.
2. Vào nhóm **Batch** → `POST /api/batch/scan-all` → **Try it out** → **Execute**.  
   - Ghi lại `jobId` trong response.
3. Vào `GET /api/batch/status/{jobId}` → dán `jobId` → **Execute** để xem tiến độ.
4. Khi `status = "Completed"` → vào `GET /api/batch/report/{jobId}` để lấy báo cáo.

### 6.2 Ví dụ gọi API bằng `curl`

```bash
# Khởi tạo job quét toàn bộ
curl -X POST https://localhost:5001/api/batch/scan-all -k

# Xem trạng thái (thay {jobId} bằng giá trị thực tế)
curl https://localhost:5001/api/batch/status/{jobId} -k

# So sánh hai student theo id
curl -X POST https://localhost:5001/api/submission/compare-students -k ^
  -H "Content-Type: application/json" ^
  -d "{\"studentIdA\":\"Anhddhse170283\",\"studentIdB\":\"AnhKVSE182347\"}"
```

## 7. Deploy bằng Docker

### 7.1 Build image

Tại thư mục gốc (`ASM_Test_V1`):

```bash
docker build -t swd-analysis:latest .
```

### 7.2 Chạy container

```bash
docker run -d \
  -p 5001:8080 \
  -e ASPNETCORE_ENVIRONMENT=Production \
  -e Settings__GeminiApiKey=YOUR_API_KEY \
  -e Settings__ImagesOutputPath=/data/ExtractedImages \
  -e Settings__ExtractedSolutionsPath=/data/ExtractedSolutions \
  -e Settings__StudentSolutionsPath=/data/Student_Solutions \
  -v D:/ASM_Data:/data \
  --name swd-analysis swd-analysis:latest
```

- Container sẽ nghe `http://0.0.0.0:8080`; map sang port tùy ý (ví dụ 5001).  
- Mount thư mục dữ liệu cục bộ vào `/data` để API truy cập và lưu ảnh.

### 7.3 Cập nhật image

Sau khi chỉnh code:

```bash
docker build -t swd-analysis:latest .
docker stop swd-analysis && docker rm swd-analysis
docker run ... (như trên)
```

## 8. Đẩy dự án lên GitHub

1. **Tạo repo** trên GitHub (https://github.com/new).
2. **Khởi tạo Git cục bộ**:
   ```bash
   cd D:/taiLieuHocIt/ki9/PRN232/ASM/ASM_Test_V1
   git init
   git add .
   git commit -m "Initial version"
   ```
3. **Thêm remote & đẩy lên**:
   ```bash
   git remote add origin https://github.com/<username>/<repo>.git
   git branch -M main          # nếu muốn dùng nhánh main
   git push -u origin main
   ```
4. **Cập nhật sau này**:
   ```bash
   git add .
   git commit -m "Describe change"
   git push
   ```

> Nếu repo đã tồn tại, bỏ qua bước `git init`. Hãy kiểm tra `appsettings.json` xem có chứa secret hay không trước khi commit; có thể tạo file `appsettings.Sample.json` làm template.

## 9. Troubleshooting nhanh

| Vấn đề | Cách xử lý |
|--------|------------|
| Job báo “Không tìm thấy file .docx” | Kiểm tra đường dẫn `ExtractedSolutionsPath`. Nếu rỗng, đảm bảo `Student_Solutions` chứa đúng cấu trúc zip; chạy lại job để hệ thống giải nén. |
| Gemini trả lỗi 502/429 | Hết quota hoặc API key sai. Kiểm tra log console và đổi key. |
| Dashboard chỉ hiện Swagger | Bạn đang mở `/swagger`. Truy cập `https://localhost:5001/`. |
| Ảnh không hiển thị | Kiểm tra quyền ghi thư mục `ExtractedImages` hoặc phần mount volume khi chạy Docker. |
| Cần reset dữ liệu | Xóa thư mục `ExtractedImages` và `ExtractedSolutions`, chạy lại `scan-all`. Hệ thống sẽ trích xuất từ đầu. |

---

Chúc bạn sử dụng thuận lợi! Nếu cần mở rộng, ưu tiên thêm service/controller mới trong `SWDAnalysisTool` và cập nhật dashboard ở `wwwroot/`.

