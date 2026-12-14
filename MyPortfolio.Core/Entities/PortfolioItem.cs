namespace MyPortfolio.Core.Entities
{
    public class PortfolioItem
    {
        public int Id { get; set; }
        public int? SortOrder { get; set; }
        public string Title { get; set; } = string.Empty;       // Tên dự án
        public string Description { get; set; } = string.Empty; // Mô tả ngắn
        public string ImageUrl { get; set; } = string.Empty;    // Link ảnh demo
        public string ProjectUrl { get; set; } = string.Empty;  // Link Github/Web
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public string? AudioUrl { get; set; } // Dấu ? nghĩa là có thể null (không bắt buộc)
        public string? VideoUrl { get; set; } // Link Video YouTube hoặc file MP4
        public string? Artist { get; set; } // Tên ca sĩ
        public string? Album { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public string? AudioSha256 { get; set; }
        public string? Lyrics { get; set; } // Lời bài hát
        public bool IsFavorite { get; set; } = false;
        public int PlayCount { get; set; } = 0; // Đếm lượt nghe
    }
}
