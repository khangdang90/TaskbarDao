# Đưa Window Islands Taskbar lên Microsoft Store

Gói để nộp là `TaskbarDao-Store.msix`, lấy ở mục Artifacts của lần chạy **store** trên GitHub Actions. Gói chưa ký, vì Store tự ký sau khi duyệt, nên không cài trực tiếp được.

## Làm một lần

Đã xong ngày 2027-01-01: giữ tên `Window Islands Taskbar` trong Partner Center và chép ba giá trị **Product identity** vào `store/identity.json`. Ba giá trị phải khớp từng ký tự, nếu không Store từ chối gói. Phải nộp trong ba tháng kể từ ngày giữ tên, nếu không sẽ mất tên.

## Mỗi lần nộp

1. Tải `TaskbarDao-Store.msix` lên mục Packages.
2. Điền trang giới thiệu theo [listing.md](listing.md).
3. Link chính sách riêng tư: trang `PRIVACY.md` của kho.
4. Chép đoạn "Restricted capabilities" và "Notes for certification" trong listing.md.

## Bản Store khác bản thường ở đâu

- Lần đầu hỏi trước khi ẩn taskbar của Windows.
- Không có nút cập nhật: Microsoft Store tự cập nhật.
- Cài đặt nằm trong thư mục riêng của gói; gỡ app là mất.
- Không mở cả hai bản cùng lúc.
