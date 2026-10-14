namespace MyPortfolio.Web.Infrastructure;

/// <summary>
/// Nguồn chân lý duy nhất cho tất cả Redis cache keys.
/// Sử dụng Version Key cho danh sách bài hát: khi có thay đổi (Create/Edit/Delete/ToggleHeart),
/// chỉ cần tăng version thì toàn bộ cache key (bao gồm mọi từ khóa tìm kiếm, mode, page)
/// đều tự động trở thành cache miss mà không cần duyệt tìm xóa từng key.
/// </summary>
public static class CacheKeys
{
    // --- Home / Index Versioning ---
    public const string HomeProjectsVersionKey = "home_projects_version_v1";

    public static string HomeProjects(string mode, string search, long version = 1)
        => $"home_projects:v{version}:{mode}:{search}";

    public static string HomeProjectsNormal(long version = 1)
        => $"home_projects:v{version}:normal:none";

    public static string HomeProjectsLibrary(long version = 1)
        => $"home_projects:v{version}:library:none";

    // Legacy backwards-compatible constants
    public const string HomeProjectsNormalLegacy = "home_projects:normal:none";
    public const string HomeProjectsLibraryLegacy = "home_projects:library:none";

    // --- Dashboard ---
    // Bump version suffix khi thay đổi DashboardStats schema
    public const string DashboardStats = "admin_dashboard_stats_v2";
    public const string DashboardAnalytics = "admin_dashboard_analytics_v1";

    // --- Profile ---
    public const string ProfileSkills = "profile_skills_v1";
    public const string ProfileUser = "profile_user_v1";
}
