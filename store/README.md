# Đưa TaskbarDao lên Microsoft Store

Gói để nộp là `TaskbarDao-Store.msix`, lấy ở mục Artifacts của lần chạy **store** trên GitHub Actions. Gói chưa ký, vì Store tự ký sau khi duyệt, nên không cài trực tiếp được.

## Làm một lần

1. Trong Partner Center, tạo app mới loại **MSIX** và giữ tên `TaskbarDao`.
2. Mở **Product identity**, so ba giá trị với `store/identity.json`. Phải khớp từng ký tự. `name` đang là giá trị đoán, chờ xác nhận sau khi giữ tên.
3. Nếu có sửa thì build lại.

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
