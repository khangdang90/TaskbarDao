# Window Islands Taskbar 1.3.2

Tên cũ: TaskbarDao. File exe, kho GitHub và thư mục cài đặt vẫn dùng tên cũ để nút Cập nhật chạy tiếp được.

Taskbar 3 đảo nổi cho Windows 10/11. Tác giả: KHANGDANG.

## Chạy

Mở `dist/TaskbarDao.exe`. Chạy được trên Windows 10/11 bản 64-bit, không cần cài thêm gì: .NET đã nằm sẵn trong file.

Thoát: chuột phải vào nền đảo hoặc nút Start, chọn **Thoát, trả lại taskbar gốc**.

## Dùng

| Muốn | Làm |
|---|---|
| Mở ổ đĩa | Bấm nút `C:`, `D:`… cạnh kính lúp. Thanh hiện đúng các ổ đang có trên máy; cắm hoặc rút USB thì nút tự thêm, bớt sau vài giây. Số % bên dưới là phần **đã dùng**. Rê chuột để xem tên ổ và dung lượng trống |
| Thoát ổ cắm rời | Chuột phải vào nút của USB, ổ cứng cắm ngoài, thẻ nhớ hoặc đĩa, chọn **Thoát ổ**. Nút biến mất là rút được. Nút còn đó thì đừng rút: đóng file đang mở rồi thử lại. |
| Mở Thùng rác | Bấm icon thùng rác cạnh các nút ổ đĩa; dung lượng rác hiện ở dưới, thùng trống thì không hiện số. Chuột phải để **Dọn sạch Thùng rác…**; Windows hỏi lại trước, xóa rồi thì **không lấy lại được** |
| Ghim app vào nhóm | Mở app, chuột phải vào icon của nó, chọn **Ghim vào nhóm**. Web app cài từ Chrome, Edge, Cốc Cốc được ghim riêng từng app. Shortcut hoặc file `.bat`: chuột phải vào tên nhóm, chọn **Ghim file hoặc shortcut…** |
| Mở hoặc bỏ ghim app | Bấm tên nhóm |
| Đổi tên, thêm, xóa, chuyển chỗ nhóm | Chuột phải vào tên nhóm. Đã xóa hết nhóm thì chuột phải vào nền đảo, chọn **Thêm nhóm…** |
| Thu nhỏ / mở lại cửa sổ | Bấm icon của cửa sổ |
| Xem và chọn Wi-Fi | Icon sóng ở đảo phải, tên mạng ở dưới (tên dài thì rê chuột vào, chữ tự chạy); bấm để mở danh sách Wi-Fi. Màu cam là không có Internet |
| Bật / tắt tốc độ download, upload, tổng hôm nay | Chuột phải vào nền đảo |
| Tự chạy khi bật máy | Chuột phải vào nền đảo, chọn **Tự chạy cùng Windows** (mặc định tắt). Đặt file exe ở chỗ cố định trước khi bật; chuyển chỗ khác thì bật lại |
| Đổi ngôn ngữ của thanh | Bấm nút `VI` / `EN` ở đảo phải |
| Dọn `%TEMP%` và cache Windows | Bấm cái chổi, xem dung lượng, chọn **Xóa hẳn**. File đã xóa **không lấy lại được** (không vào Thùng rác). Chỉ xóa file cũ hơn 24 giờ, bỏ qua file đang dùng, không đụng trình duyệt |
| Đặt ảnh làm nền thanh | Chuột phải vào nền đảo, chọn **Ảnh nền cho thanh…**. Ảnh thu theo chiều cao thanh, không kéo dãn, nằm bên trái; phần còn lại đổ dần theo màu của ảnh. Chỗ ảnh sáng được phủ tối bớt để chữ dễ đọc. Chọn **Bỏ ảnh nền, dùng kính** để quay lại kính lỏng |
| Gỡ phần mềm | Chuột phải vào icon app đang mở, chọn **Gỡ** kèm tên app; hoặc bấm cái chổi, chọn **Gỡ phần mềm…**. Thanh chạy trình gỡ của chính app đó, rồi liệt kê thư mục có thể còn sót kèm lý do và mức chắc chắn. Không mục nào được tick sẵn; mục bạn tick được chuyển vào Thùng rác. Không đụng registry. App Store thì gỡ trong Settings |
| Mở bảng icon ẩn (khay hệ thống) | Bấm mũi tên ở cuối bên phải |
| Hiện tạm taskbar gốc | Chuột phải vào mũi tên đó; rời chuột khoảng 3 giây thì tự ẩn |

Đồng hồ hiện giờ, ngày và múi giờ hiện tại, theo múi giờ đặt trong Windows. Bấm vào đồng hồ để xem giờ và ngày UTC.

Ba đảo có mặt kính lỏng: bẻ cong hình nền desktop nằm phía sau. Hình nền có họa tiết thì thấy rõ, nền một màu thì chỉ thấy viền sáng. Đổi hình nền thì kính tự đổi theo sau vài giây.

## Cập nhật

Bấm nút hai mũi tên xoay vòng ở đảo phải. App tìm bản mới hơn theo thứ tự:

1. File `TaskbarDao.exe` trong thư mục cập nhật (chọn ngay trong menu của nút này). Dùng được thư mục trên máy, USB, hoặc thư mục Google Drive đã đồng bộ.
2. GitHub Releases của kho `khangdang90/TaskbarDao`. Muốn lấy từ kho khác thì sửa `UpdateRepo` trong `config.json`. Bản phát hành cần có tag dạng `v1.2.0` và file tên `TaskbarDao.exe`.

Chọn **Cập nhật và mở lại**: app đối chiếu mã SHA-256, tự thay file, tự mở lại; cài đặt giữ nguyên. Số phiên bản phải tăng thì mới được coi là bản mới (sửa `<Version>` trong `TaskbarDao.csproj`).

## File cấu hình

`config.json` nằm trong `%APPDATA%\TaskbarDao`. Chuột phải vào nền đảo, chọn **Mở file cấu hình** để sửa, rồi chọn **Tải lại cấu hình**.

Chuyển sang máy khác: chỉ cần copy `TaskbarDao.exe`. Muốn giữ cài đặt thì copy thêm `config.json` vào `%APPDATA%\TaskbarDao` của máy kia.

```json
{
  "Language": "vi",
  "UpdateFolder": "",
  "UpdateRepo": "khangdang90/TaskbarDao",
  "ShowDownload": true,
  "ShowUpload": true,
  "ShowDailyDownload": true,
  "Groups": [
    { "Name": "Công việc", "Apps": [ { "Name": "Notepad", "Path": "C:\\Windows\\notepad.exe", "Arguments": "" } ] }
  ]
}
```

File bị lỗi cú pháp thì app dùng cấu hình mặc định và giữ bản lỗi ở `config.json.bak`.

`traffic.json` (cùng thư mục) giữ tổng download trong ngày. Chỉ tính phần tải trong lúc thanh đang chạy; sang ngày mới theo giờ máy thì về 0.

## Nếu taskbar gốc không hiện lại

App có một tiến trình canh gác tự trả lại taskbar khi app chính bị tắt đột ngột. Nếu vẫn không thấy taskbar, bấm `Win+R` rồi chạy file `TaskbarDao.exe` kèm tham số `--restore`, hoặc khởi động lại Windows Explorer trong Task Manager.

## Giới hạn

- Chỉ chạy trên màn hình chính.
- Icon khay của app khác chỉ xem được trong bảng icon ẩn hoặc trên taskbar gốc.
- Số thứ tự desktop ảo chỉ hiện khi có từ 2 desktop trở lên.
- Đã thử trên Windows 11. Windows 10: chưa kiểm chứng.

## Build lại

```powershell
dotnet publish TaskbarDao -c Release -o dist
```

## Giấy phép

MIT, xem file [LICENSE](LICENSE). Phần của bên thứ ba: xem [NOTICE.md](NOTICE.md).
