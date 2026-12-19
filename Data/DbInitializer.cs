using FoodRescue.Models;
using Microsoft.AspNetCore.Identity;

namespace FoodRescue.Data;

public static class DbInitializer
{
    public static async Task SeedRolesAndAdminAsync(IServiceProvider serviceProvider, IConfiguration configuration)
    {
        var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = serviceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        string[] roles =
        {
            FoodConstants.Roles.Customer,
            FoodConstants.Roles.Shopkeeper,
            FoodConstants.Roles.Admin
        };

        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        // Seed only the hidden Admin account; no demo customers, shopkeepers, or food items.
        var adminEmail = configuration["AdminSeed:Email"] ?? "admin@foodrescue.com";
        var adminPassword = configuration["AdminSeed:Password"] ?? "ChangeMe@Admin123!";
        var adminFullName = configuration["AdminSeed:FullName"] ?? "Platform Administrator";

        var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
        if (existingAdmin == null)
        {
            var adminUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = adminFullName,
                Role = FoodConstants.Roles.Admin,
                EmailConfirmed = true,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            var result = await userManager.CreateAsync(adminUser, adminPassword);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(adminUser, FoodConstants.Roles.Admin);
            }
        }
    }
}
