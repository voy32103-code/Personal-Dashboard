# Night Radio · Hệ thống giao diện

Giao diện dùng Razor Pages hiện có. Không có SPA hay framework giao diện mới. Hợp đồng API, dữ liệu và SignalR được giữ nguyên.

## Tài nguyên và cấu trúc

- `wwwroot/css/site.css` chứa nền tảng, component, trang, responsive và hỗ trợ giảm chuyển động. Tên biến bắt đầu bằng `--nr-`.
- `Pages/Shared/_Layout.cshtml` chứa shell, audio và logic phát hiện có. `wwwroot/js/night-radio.js` bổ sung menu, dialog, queue và accessibility.
- `Pages/Portfolio/_ItemFields.cshtml` dùng chung ba trường thông tin chính, giữ prefix `PortfolioItem`.
- `Areas/Identity/Pages/_Layout.cshtml` đưa các trang tài khoản do Identity sinh vào cùng hệ thống giao diện.
- `wwwroot/night-radio/` chứa SVG pixel tự dựng, ảnh bìa dự phòng và VT323 kèm giấy phép OFL. Kit được mô tả trong prompt không hiện diện khi triển khai.

## Quy ước

| Thành phần | Giá trị |
|---|---|
| Nền | #181125 |
| Bề mặt | #2D203B |
| Bề mặt nổi | #422B50 |
| Viền | #A97EBB |
| Chữ | #FFF2CD và #D8C3E2 |
| Hành động chính | #FFAA8B, chữ #301A38 |
| Hành động phụ | Bề mặt tối, viền tím |
| Yêu thích và xóa | #FF8EAD, có chữ hoặc nhãn |
| Tiêu đề | VT323 cục bộ, fallback monospace |
| Nội dung và biểu mẫu | Segoe UI, Arial, sans-serif |
| Focus | Viền bạc hà 3 px, offset 4 px |
| Chuyển trạng thái | 140–160 ms, tắt khi prefers-reduced-motion |
| Nội dung | Tối đa 1264 px, lề mobile 16 px |

Audio được quản lý một lần trong layout. Mở hoặc thu nhỏ cassette không tạo audio, kết nối hoặc lượt nghe mới. Các sự kiện phát nhận từ phòng không đi qua luồng đếm phát cục bộ. Trang chi tiết không tự phát khi truy cập.

Các lỗi form hiển thị ở trường và summary. Form tạo và sửa giữ tên binder, token, multipart và upload service. Trường liên kết dự án là tùy chọn, ảnh dự phòng được gán trong handler. Nhập LRC hoặc nhận phản hồi tìm lời muộn không được ghi đè phần lời vừa sửa.

## Kiểm tra

`dotnet test MyPortfolio.sln -c Release` và `node --test tests/portfolio.test.cjs`.

`tests/night-radio.browser.cjs` kiểm tra shell, overflow, các trang công khai và Escape. Chạy với Playwright Core có sẵn trong môi trường kiểm thử, `NR_BASE_URL` là URL loopback và `NR_CHROME` là đường dẫn Chrome nếu khác mặc định. Script giới hạn máy chủ thử nghiệm ở localhost.

Kiểm tra đầy đủ lần triển khai gồm PostgreSQL riêng, tài khoản khách/thường/chủ trang, 58 lượt mở trang và kích thước, SignalR hai phiên, đếm lượt nghe, liên hệ, tải CV và tạo/sửa/xóa dữ liệu thử. Không đưa dữ liệu thử vào mã giao diện.
