@echo off
chcp 65001 >nul
echo ========================================
echo CÔNG CỤ GIẢI NÉN BÀI LÀM TỰ ĐỘNG
echo ========================================
echo.

cd StudentSolutionExtractor

if exist "bin\Release\net8.0\StudentSolutionExtractor.exe" (
    echo Đang chạy công cụ giải nén...
    echo.
    "bin\Release\net8.0\StudentSolutionExtractor.exe" "%~dp0SWD392_SU25_PE_2ndFE_Block10w (2)\Student_Solutions"
) else (
    echo Chưa build project. Đang build...
    dotnet build -c Release
    echo.
    echo Đang chạy công cụ giải nén...
    echo.
    dotnet run -- "%~dp0SWD392_SU25_PE_2ndFE_Block10w (2)\Student_Solutions"
)

pause

