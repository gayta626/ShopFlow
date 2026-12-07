using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using ShopFlow.Api.Entities;

namespace ShopFlow.Api.Data;

public static class DbSeeder
{
    public static async Task<int> SeedAsync(ShopFlowDbContext db,
        IConfiguration configuration, IPasswordHasher<User> passwordHasher)
    {
        var email = configuration["SeedAdmin:Email"]?.Trim();
        var password = configuration["SeedAdmin:Password"];
        var fullName = (configuration["SeedAdmin:FullName"] ?? "ShopFlow Admin").Trim();
        if (!string.IsNullOrEmpty(email) || !string.IsNullOrEmpty(password))
        {
            if (string.IsNullOrWhiteSpace(email) || email.Length > 254 ||
                !new EmailAddressAttribute().IsValid(email) ||
                string.IsNullOrWhiteSpace(password) || password.Length is < 8 or > 128 ||
                fullName.Length is < 2 or > 100)
                throw new InvalidOperationException("Cấu hình SeedAdmin không hợp lệ: cần email, mật khẩu 8–128 ký tự và tên 2–100 ký tự.");

            var normalizedEmail = email.ToLowerInvariant();
            var existing = await db.Users.SingleOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail);
            if (existing is not null && existing.Role != UserRole.Admin)
                throw new InvalidOperationException("Email seed đã thuộc tài khoản không phải Admin; hãy dùng email riêng chưa đăng ký.");

            // Seed không đổi mật khẩu hoặc nâng quyền tài khoản đã tồn tại.
            if (existing is null)
            {
                var admin = new User
                {
                    Email = email, NormalizedEmail = normalizedEmail,
                    FullName = fullName, Role = UserRole.Admin
                };
                admin.PasswordHash = passwordHasher.HashPassword(admin, password);
                admin.Cart = new Cart { User = admin };
                db.Users.Add(admin);
            }
        }

        const string categoryName = "75%";
        const string sku = "DEMO75-BLK-LIN";

        var category = await db.Categories.SingleOrDefaultAsync(c => c.NormalizedName == categoryName);

        if (category == null)
        {
            category = new Category
            {
                Name = categoryName,
                NormalizedName = categoryName
            };
            db.Categories.Add(category);
        }

        var productExists = await db.Products.AnyAsync(p => p.Sku == sku);

        if (!productExists)
        {
            var product = new Product
            {
                Sku = sku,
                Name = "Ban phim mau 75%",
                Brand = "Demo",
                Color = "Black",
                SwitchType = SwitchType.Linear,
                Connectivity = Connectivity.Wired,
                IsHotSwappable = true,
                Description = "Du lieu gia dung de hoc va kiem thu.",
                Price = 1500000m,
                Stock = 10,
                Category = category
            };
            db.Products.Add(product);
        }
        // Tra ve so entity EF thuc su luu; 0 nghia la khong co thay doi.
        return await db.SaveChangesAsync();
    }
}
