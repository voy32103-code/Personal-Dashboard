using System;

namespace MyPortfolio.Core.DTOs
{
    /// <summary>
    /// DTO đại diện cho thẻ bài hát hiển thị trên trang chủ (Index), bỏ cột Lyrics dung lượng lớn
    /// </summary>
    public class PortfolioItemDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public string ProjectUrl { get; set; } = string.Empty;
        public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
        public string? AudioUrl { get; set; }
        public string? VideoUrl { get; set; }
        public string? Artist { get; set; }
        public bool IsFavorite { get; set; }
        public int PlayCount { get; set; }
    }
}
