# Night Radio · Hệ thống giao diện

Giao diện dùng Razor Pages hiện có. Không có SPA hay framework giao diện mới. Hợp đồng API, dữ liệu và SignalR được giữ nguyên.

## Tài nguyên và cấu trúc

- `wwwroot/css/site.css` chứa nền tảng, component, trang, responsive và hỗ trợ giảm chuyển động. Tên biến bắt đầu bằng `--nr-`.
- `Pages/Shared/_Layout.cshtml` chứa shell, audio và logic phát hiện có. `wwwroot/js/night-radio.js` bổ sung menu, dialog, queue và accessibility.
- `Pages/Portfolio/_ItemFields.cshtml` dùng chung ba trường thông tin chính, giữ prefix `PortfolioItem`.
- `Areas/Identity/Pages/_Layout.cshtml` đưa các trang tài khoản do Identity sinh vào cùng hệ thống giao diện.
- `wwwroot/night-radio/` chứa SVG pixel tự dựng, ảnh bìa dự phòng và VT323 kèm giấy phép OFL. Kit được mô tả trong prompt không hiện diện khi triển khai.

## Quy ước

Mưa tím là giao diện mặc định. Bốn biến thể dùng cùng biến CSS trên `html[data-theme]`. Màu nền, bề mặt, chữ, đường viền, trạng thái chọn, biểu mẫu và máy phát cùng đổi theo chủ đề.

| Chủ đề | Khóa | Nền | Bề mặt | Nút chính | Điểm nhấn |
|---|---|---|---|---|---|
| Mưa tím | rain | #141124 | #211E38 | #FFB79F | #C1B0FF |
| Night City Pop | citypop | #080F2C | #111F49 | #FF97CF | #66EBFC |
| Thượng Hải | shanghai | #1C1017 | #311C23 | #FF8975 | #FFCF81 |
| Hoàng hôn | sunset | #231621 | #382433 | #FFC481 | #F6A8C2 |
| Vườn trăng | moon | #081923 | #112D38 | #7FE6CB | #93CCFF |

Dùng VT323 cục bộ cho nhận diện, nhãn và đồng hồ. Tiêu đề, đoạn văn và biểu mẫu dùng Segoe UI hoặc Arial. Viền focus rộng 3 px, cách phần tử 4 px. Các chuyển đổi màu và ánh sáng kéo dài tối đa 500 ms và tắt khi hệ thống yêu cầu giảm chuyển động.

Audio được quản lý một lần trong layout. Mở hoặc thu nhỏ cassette không tạo audio, kết nối hoặc lượt nghe mới. Các sự kiện phát nhận từ phòng không đi qua luồng đếm phát cục bộ. Trang chi tiết không tự phát khi truy cập.

Các lỗi form hiển thị ở trường và summary. Form tạo và sửa giữ tên binder, token, multipart và upload service. Trường liên kết dự án là tùy chọn, ảnh dự phòng được gán trong handler. Nhập LRC hoặc nhận phản hồi tìm lời muộn không được ghi đè phần lời vừa sửa.

## Kiểm tra

`dotnet test MyPortfolio.sln -c Release` và `node --test tests/portfolio.test.cjs`.

`tests/night-radio.browser.cjs` kiểm tra shell, overflow, các trang công khai và Escape. Chạy với Playwright Core có sẵn trong môi trường kiểm thử, `NR_BASE_URL` là URL loopback và `NR_CHROME` là đường dẫn Chrome nếu khác mặc định. Script giới hạn máy chủ thử nghiệm ở localhost.

Kiểm tra đầy đủ lần triển khai gồm PostgreSQL riêng, tài khoản khách/thường/chủ trang, 58 lượt mở trang và kích thước, SignalR hai phiên, đếm lượt nghe, liên hệ, tải CV và tạo/sửa/xóa dữ liệu thử. Không đưa dữ liệu thử vào mã giao diện.

## Cảnh động và cá nhân hóa

Năm tranh SVG trong `wwwroot/night-radio/scenes/` dùng các lớp riêng để chuyển động mưa, mây, tàu điện, thuyền, đèn lồng và mặt nước. Partial `_NightScene.cshtml` dùng chung cho trang chủ, menu cá nhân hóa và máy cassette. `night-scenes.js` chỉ điều khiển phần hiển thị, không can thiệp vào nhạc, hàng đợi hoặc SignalR.

- Cảnh tải theo lựa chọn, dùng lại trong phiên trang. Khi tải lỗi, giữ tranh trước đó và cho phép thử lại. Mỗi bản SVG có tiền tố ID riêng cho các gradient.
- Lưu tên cảnh bằng `nightRadio.scene.v1`, trạng thái chuyển động bằng `nightRadio.sceneMotion.v1`. Áp dụng bảng màu trước lần vẽ đầu tiên. Tạm dừng khi tab ẩn, tranh ngoài vùng nhìn hoặc người dùng chọn dừng. Tôn trọng `prefers-reduced-motion`.
- Biệt danh tùy chọn tối đa 16 ký tự lưu trong `nightRadio.nickname.v1` ở trình duyệt. Để trống rồi lưu để xóa. Hiển thị bằng `textContent`, không gửi tới máy chủ.
- `tests/night-scenes.browser.cjs` kiểm tra năm bảng màu trên desktop và mobile, thay đổi trang, lưu và xóa biệt danh, đồng bộ với cassette, chuyển động thực tế, thử lại sau lỗi và số yêu cầu CountPlay.
