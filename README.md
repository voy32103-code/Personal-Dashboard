# MyPortfolio · Portfolio cá nhân và trình phát nhạc

[Demo](https://my-portfolio-web-ex66.onrender.com) · [Mã nguồn](https://github.com/voy32103-code/MyPortfolio)

Ứng dụng ASP.NET Core 9 kết hợp hồ sơ của Võ Hưng Yên, thư viện dự án, trình phát nhạc và trang quản trị. Mỗi `PortfolioItem` có thể chứa mô tả dự án, liên kết, ảnh, audio, video và lời bài hát.

## Sử dụng

- **Trang chủ và thư viện** hỗ trợ tìm theo tên, nghệ sĩ và mô tả. Chủ trang quản lý danh sách yêu thích chung. Khi kéo thả, thứ tự phát thay đổi ngay và giữ nguyên bài đang nghe. Thứ tự do chủ trang đặt được lưu trong PostgreSQL. Khách có thể lưu thứ tự riêng cho từng chế độ trên trình duyệt.
- **Trình phát** hỗ trợ chuyển bài, tua, lặp, trộn bài, video và đồng bộ lệnh qua phòng SignalR `default`. Trình duyệt gửi yêu cầu tăng lượt nghe khi bài đã bắt đầu phát. Tạm dừng, tiếp tục hoặc tua trong cùng lượt phát không tạo thêm lượt.
- **Lời bài hát** có thể nhập thủ công, tải từ tệp LRC hoặc tìm qua LRCLIB. Trang chi tiết hỗ trợ bấm vào câu hát để tua nhạc. Phần hiển thị và API tự điền đều dùng `LrcParser`.
- **Hồ sơ** tại `/Profile` dùng PDF có sẵn tại `MyPortfolio.Web/wwwroot/uploads/HungYen_CV.pdf` và ảnh QR tại `wwwroot/img/my-qr.png`. Khi đổi CV hoặc địa chỉ đích, hãy kiểm tra lại cả hai tệp. Nút phát giới thiệu xuất hiện khi có `wwwroot/audio/intro.mp3`.
- **Thống kê** tại `/Admin/Dashboard` hiển thị lượt nghe, top 10, lượt tải CV theo ngày UTC trong 7 ngày và các lượt tải gần nhất. Hệ thống ghi nhận các yêu cầu qua nút tải khi đã đọc được PDF, không đếm lượt xem hồ sơ, truy cập PDF trực tiếp hoặc lượt quét QR. Nhật ký lưu IP và user agent. Dashboard che một phần IP và dùng mạng con để tra vị trí gần đúng.
- **Liên hệ** tại `/Contact` lưu lời nhắn vào PostgreSQL trước khi thử gửi thông báo. Chủ trang đọc lời nhắn tại `/Admin/Inbox` kể cả khi chưa bật SMTP hoặc email gặp lỗi. Mỗi IP có tối đa 5 yêu cầu gửi trong 5 phút.

## Chạy cục bộ

Cần .NET 9 SDK và PostgreSQL. Có thể chạy PostgreSQL, Redis, Prometheus và Grafana bằng `docker compose up -d`. Web chạy riêng bằng .NET hoặc Dockerfile. Không dùng thông tin đăng nhập mẫu của Docker Compose cho môi trường thật.

Cấu hình qua biến môi trường hoặc .NET User Secrets của `MyPortfolio.Web`. Không lưu mật khẩu hay khóa thật vào Git.

| Biến môi trường | Ý nghĩa |
|---|---|
| `ConnectionStrings__DefaultConnection` | Chuỗi kết nối PostgreSQL dùng cho EF Core và Identity. |
| `ConnectionStrings__RedisConnection` | Tùy chọn. Khi bỏ trống, ứng dụng dùng cache bộ nhớ. |
| `Authentication__Google__ClientId`, `Authentication__Google__ClientSecret` | Cấu hình Google OAuth cho đăng nhập. |
| `Authentication__OwnerEmail` | Email được cấp quyền quản trị. Mặc định là email chủ trang trong `OwnerEmailValidator.cs`. Đăng ký công khai không được dùng địa chỉ quản trị chưa xác minh. |
| `CLOUDINARY_URL` | Tài khoản Cloudinary để tải ảnh và audio. Có thể dùng nhóm cấu hình `Cloudinary` thay thế. |
| `Contact__Smtp__Host`, `Contact__Smtp__Port` | Bỏ trống Host để chỉ dùng hộp thư quản trị. Khi bật SMTP, máy chủ cần hỗ trợ STARTTLS. Cổng mặc định là 587. |
| `Contact__Smtp__From`, `Contact__Smtp__To` | Địa chỉ gửi và nhận thông báo. Email của khách nằm ở trường Reply-To. |
| `Contact__Smtp__Username`, `Contact__Smtp__Password` | Tài khoản và mật khẩu SMTP nếu nhà cung cấp yêu cầu. |

Khi khởi động, Web tự áp dụng migration và tạo hồ sơ mặc định nếu chưa có. Kiểm tra chuỗi kết nối trước khi chạy. Migration `AddContactInboxAndPlaylistOrder` tạo bảng `ContactMessages`, thêm `SortOrder` và bổ sung `IsFavorite` nếu còn thiếu. Tệp `migration_script.sql` dành cho quy trình triển khai bằng SQL.

```powershell
dotnet restore MyPortfolio.sln
dotnet watch --project MyPortfolio.Web run
```

Cấu hình HTTP cục bộ dùng cổng 5026. Prometheus lấy số liệu tại `host.docker.internal:5026/metrics`. Swagger chỉ bật trong môi trường Development.

## Kiểm thử

Từ thư mục chứa solution, chạy xUnit bằng .NET và kiểm thử JavaScript bằng Node.js 22 trở lên. Các kiểm thử JavaScript dùng thư viện chuẩn của Node.js.

```powershell
dotnet test MyPortfolio.sln -c Release
node --test tests/portfolio.test.cjs
```

## Cấu trúc

| Project | Nội dung |
|---|---|
| `MyPortfolio.Core` | Entity, DTO và hợp đồng dịch vụ lời bài hát. |
| `MyPortfolio.Infrastructure` | EF Core, Npgsql, migration, dịch vụ LRCLIB. |
| `MyPortfolio.Web` | Razor Pages, Identity, API, SignalR, Cloudinary, cache, SMTP và OpenTelemetry. |
| `MyPortfolio.Tests` | Kiểm thử C# với xUnit, Moq và EF Core InMemory. |
| `tests/` | Kiểm thử hồi quy trình phát, thứ tự kéo thả và nhập lời bài hát. |

Tác giả • Võ Hưng Yên · [voy32103@gmail.com](mailto:voy32103@gmail.com)
