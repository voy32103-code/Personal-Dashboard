using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MyPortfolio.Infrastructure.Data;

namespace MyPortfolio.Web.Infrastructure;

// Không cho phép đăng ký công khai bằng email quản trị chưa xác minh.
public sealed class OwnerEmailValidator(ApplicationDbContext db, IConfiguration configuration)
    : IUserValidator<IdentityUser>
{
    public static string OwnerEmail(IConfiguration configuration)
        => configuration["Authentication:OwnerEmail"] ?? "voy32103@gmail.com";

    public async Task<IdentityResult> ValidateAsync(UserManager<IdentityUser> manager, IdentityUser user)
    {
        var owner = manager.NormalizeEmail(OwnerEmail(configuration));
        if (user.EmailConfirmed || manager.NormalizeEmail(user.Email) != owner)
            return IdentityResult.Success;

        // Giữ nguyên tài khoản quản trị đã có trong CSDL.
        if (await db.Set<IdentityUser>().AnyAsync(u => u.Id == user.Id && u.NormalizedEmail == owner))
            return IdentityResult.Success;

        return IdentityResult.Failed(new IdentityError
        {
            Code = "ReservedEmail",
            Description = "Không thể đăng ký địa chỉ này. Vui lòng đăng nhập bằng Google."
        });
    }
}
