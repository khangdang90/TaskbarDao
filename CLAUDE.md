# TaskbarDao (tên hiển thị: Window Islands Taskbar)

Thanh taskbar 3 đảo nổi cho Windows, C# WPF, .NET 10. Cách dùng xem README.md, nguồn và giấy phép xem NOTICE.md.

- Test: `dotnet test TaskbarDao.Tests -c Release`. Đóng gói: `dotnet publish TaskbarDao -c Release -o dist`.
- Chạy test ở `D:\KhangPro\TaskbarDao`: thư mục có đường dẫn quá dài làm test không chạy được.
- Lên bản mới: đổi `<Version>` trong csproj và số ở đầu README.md, rồi chép exe vào `D:\KhangPro\TaskbarDao` thành hai file `TaskbarDao.exe` và `TaskbarDao-<số bản>.exe`.
- Giữ `ProductName` là `TaskbarDao` và file trên GitHub Releases là `TaskbarDao.exe`: nút Cập nhật của bản cũ dựa vào hai tên này.
- Chữ trên giao diện luôn có đủ hai thứ tiếng: `T("tiếng Việt", "English")`.
- Thử chức năng gỡ phần mềm chỉ bằng app giả, không gỡ app thật.
- Không push, phát hành hay nộp Store khi chưa được đồng ý.
- Thêm thư viện hoặc lấy code, hình từ nơi khác thì ghi vào NOTICE.md.
