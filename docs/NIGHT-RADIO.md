# Night Radio · Hệ thống giao diện

Giao diện dùng Razor Pages hiện có. Không có SPA hay framework giao diện mới. Hợp đồng API, dữ liệu và SignalR được giữ nguyên.

## Tài nguyên và cấu trúc

- `wwwroot/css/site.css` chứa nền tảng, component, trang, responsive và hỗ trợ giảm chuyển động. Tên biến bắt đầu bằng `--nr-`.
- `Pages/Shared/_Layout.cshtml` chứa shell, audio và logic phát hiện có. `wwwroot/js/night-radio.js` bổ sung menu, dialog, queue và accessibility.
- `Pages/Portfolio/_ItemFields.cshtml` dùng chung ba tab Thông tin, Tệp & liên kết, Lời bài hát cho Create và Edit. Các trường dữ liệu giữ prefix `PortfolioItem`. `ImageUpload` và `AudioUpload` vẫn thuộc PageModel. `wwwroot/js/item-editor.js` chuyển đến tab có lỗi và bỏ qua phản hồi tìm lời khi nội dung đã đổi.
- `Areas/Identity/Pages/_Layout.cshtml` đưa các trang tài khoản do Identity sinh vào cùng hệ thống giao diện.
- `wwwroot/night-radio/art/` chứa A01 nguyên bản và các vùng tranh không chữ tách từ bộ NightRadioRefs. Trang chủ dùng A01, Kệ băng dùng `ke-bang.png`, Liên hệ dùng `thu-tay.png` và `thu-tay-mobile.png`. Ảnh dự án, bìa bài và ảnh hồ sơ ưu tiên dữ liệu hiện có.
- `wwwroot/night-radio/match/` chứa bản PNG gốc 941 × 1672 và phông RoomPixel. `night-match.css` nạp sau các stylesheet chung. Các vùng ảnh dùng chung một tệp nền. Phần minh họa lấy dải Y 64–938, vỏ màn hình 938–1109, băng 1109–1405, thanh thời gian 1405–1480 và cụm phím 1480–1672. Không thay ảnh bằng tệp có tỉ lệ khác.
- Màn hình bài hát, tiêu đề, tim và dòng thời gian được cập nhật từ player hiện có. Trạng thái phát dùng `data-nrx-playing`, thanh tua dùng `--nrx-position`. Khi chưa có dữ liệu yêu thích, màn hình hiển thị bìa. Với bài đã biết trạng thái, khách thấy biểu tượng, chủ trang dùng nút cập nhật theo quyền hiện có.
- `night-match.js` điều khiển ngăn phụ trên màn hình hẹp hoặc dọc. Escape đóng ngăn trước khi thu nhỏ máy. Tên quá dài được thu nhỏ rồi cuộn và vẫn có thể đọc trong hàng đợi. Bật giảm chuyển động để dừng hiệu ứng.

## Quy ước

Mưa tím là giao diện mặc định. Bốn biến thể dùng cùng biến CSS trên `html[data-theme]`. Màu nền, bề mặt, chữ, đường viền, trạng thái chọn, biểu mẫu và máy phát cùng đổi theo chủ đề.

| Chủ đề | Khóa | Nền | Bề mặt | Nút chính | Điểm nhấn |
|---|---|---|---|---|---|
| Mưa tím | rain | #351637 | #3C1C40 | #FF9A88 | #A9D8BD |
| Night City Pop | citypop | #080F2C | #111F49 | #FF97CF | #66EBFC |
| Thượng Hải | shanghai | #1C1017 | #311C23 | #FF8975 | #FFCF81 |
| Hoàng hôn | sunset | #231621 | #382433 | #FFC481 | #F6A8C2 |
| Vườn trăng | moon | #081923 | #112D38 | #7FE6CB | #93CCFF |

Dùng RoomPixel cục bộ cho tên máy, tiêu đề và đồng hồ mở rộng. Đoạn văn và biểu mẫu dùng phông sans-serif hệ thống. Viền focus nằm trong phím để tránh bị cắt ở các góc. Các chuyển đổi màu và ánh sáng kéo dài tối đa 500 ms và tắt khi hệ thống yêu cầu giảm chuyển động.

Phần giao diện ngoài máy đổi màu theo bảng trên. Vỏ máy mở rộng giữ màu gốc của tranh.

Audio được quản lý một lần trong layout. Mở hoặc thu nhỏ cassette không tạo audio, kết nối hoặc lượt nghe mới. Các sự kiện phát nhận từ phòng không đi qua luồng đếm phát cục bộ. Trang chi tiết không tự phát khi truy cập.

Các lỗi form hiển thị ở trường và summary. Form tạo và sửa giữ tên binder, token, multipart và upload service. Trường liên kết dự án là tùy chọn, ảnh dự phòng được gán trong handler. Nhập LRC hoặc nhận phản hồi tìm lời muộn không được ghi đè phần lời vừa sửa.

## Kiểm tra

`dotnet test MyPortfolio.sln -c Release` và `node --test tests/portfolio.test.cjs`.

`tests/night-radio.browser.cjs` kiểm tra shell, overflow, các trang công khai và Escape. Chạy với Playwright Core có sẵn trong môi trường kiểm thử, `NR_BASE_URL` là URL loopback và `NR_CHROME` là đường dẫn Chrome nếu khác mặc định. Script giới hạn máy chủ thử nghiệm ở localhost.

Kiểm tra đầy đủ lần triển khai gồm PostgreSQL riêng, tài khoản khách/thường/chủ trang, các màn hình ở 360×640, 390×844, 768×1024, 1280×720 và 1440×900, SignalR hai phiên, đếm lượt nghe, liên hệ, tải CV và tạo/sửa/xóa dữ liệu thử. Không đưa dữ liệu thử vào mã giao diện.

## Cảnh động và cá nhân hóa

Cảnh mưa mặc định giữ nguyên tranh PNG và thêm chuyển động mưa trên ô kính. Bốn chủ đề khác ghép phần ngoại cảnh từ SVG vào vùng kính. Nội thất và vỏ máy vẫn dùng PNG gốc. Partial `_NightScene.cshtml` dùng chung cho trang chủ, menu cá nhân hóa và máy cassette. `night-scenes.js` chỉ điều khiển phần hiển thị, không can thiệp vào nhạc, hàng đợi hoặc SignalR.

- Cảnh tải theo lựa chọn, dùng lại trong phiên trang. Khi tải lỗi, giữ tranh trước đó và cho phép thử lại. Mỗi bản SVG có tiền tố ID riêng cho các gradient.
- Lưu tên cảnh bằng `nightRadio.scene.v1`, trạng thái chuyển động bằng `nightRadio.sceneMotion.v1`. Áp dụng bảng màu trước lần vẽ đầu tiên. Tạm dừng khi tab ẩn, tranh ngoài vùng nhìn hoặc người dùng chọn dừng. Tôn trọng `prefers-reduced-motion`.
- Biệt danh tùy chọn tối đa 16 ký tự lưu trong `nightRadio.nickname.v1` ở trình duyệt. Để trống rồi lưu để xóa. Hiển thị bằng `textContent`, không gửi tới máy chủ.
- `tests/night-scenes.browser.cjs` kiểm tra năm bảng màu trên desktop và mobile, thay đổi trang, lưu và xóa biệt danh, đồng bộ với cassette, chuyển động thực tế, thử lại sau lỗi và số yêu cầu CountPlay.
