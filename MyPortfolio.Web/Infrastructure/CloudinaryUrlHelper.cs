using System;

namespace MyPortfolio.Web.Infrastructure
{
    public static class CloudinaryUrlHelper
    {
        private const string UploadMarker = "/image/upload/";

        /// <summary>
        /// Tối ưu URL ảnh Cloudinary bằng cách chèn tham số biến đổi (f_auto, q_auto, width, crop) vào lúc render.
        /// Giữ nguyên các URL không thuộc Cloudinary hoặc không có định dạng /image/upload/.
        /// Không làm biến đổi dữ liệu lưu trong cơ sở dữ liệu.
        /// </summary>
        /// <param name="url">URL ảnh gốc</param>
        /// <param name="width">Chiều rộng mong muốn (mặc định 400px cho card Index, 800px cho Details)</param>
        /// <param name="crop">Chế độ crop (mặc định "fill")</param>
        /// <returns>URL tối ưu hóa định dạng và chất lượng</returns>
        public static string ToOptimizedCloudinaryUrl(this string? url, int width = 400, string crop = "fill")
        {
            if (string.IsNullOrWhiteSpace(url))
                return url ?? string.Empty;

            // URL không phải Cloudinary hoặc không có marker /image/upload/ -> giữ nguyên
            if (!url.Contains("res.cloudinary.com", StringComparison.OrdinalIgnoreCase) ||
                !url.Contains(UploadMarker, StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            // Nếu URL đã được chèn transformation f_auto hoặc đúng width -> tránh trùng lặp
            if (url.Contains("/image/upload/f_auto", StringComparison.OrdinalIgnoreCase) ||
                url.Contains($"/image/upload/w_{width}", StringComparison.OrdinalIgnoreCase))
            {
                return url;
            }

            var transform = $"f_auto,q_auto,w_{width},c_{crop}";
            var markerIndex = url.IndexOf(UploadMarker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex < 0)
                return url;

            var insertPos = markerIndex + UploadMarker.Length;
            return url.Substring(0, insertPos) + transform + "/" + url.Substring(insertPos);
        }
    }
}
