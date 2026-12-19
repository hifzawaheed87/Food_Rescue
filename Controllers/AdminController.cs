using FoodRescue.Data;
using FoodRescue.Models;
using FoodRescue.Models.ViewModels;
using FoodRescue.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Controllers;

public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEmailService _emailService;
    private readonly IExpiryService _expiryService;
    private readonly ILogger<AdminController> _logger;

    public AdminController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IEmailService emailService,
        IExpiryService expiryService,
        ILogger<AdminController> logger)
    {
        _db = db;
        _userManager = userManager;
        _emailService = emailService;
        _expiryService = expiryService;
        _logger = logger;
    }

    // Dedicated hidden Admin login route (never linked in public navigation)
    [HttpGet("/admin-portal/login")]
    [AllowAnonymous]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true && User.IsInRole(FoodConstants.Roles.Admin))
        {
            return RedirectToAction(nameof(Index));
        }

        return View(new AdminLoginViewModel());
    }

    [HttpPost("/admin-portal/login")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(AdminLoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (user == null || !user.IsActive || !await _userManager.IsInRoleAsync(user, FoodConstants.Roles.Admin))
        {
            ModelState.AddModelError(string.Empty, "Invalid administrator credentials.");
            return View(model);
        }

        bool validPass = await _userManager.CheckPasswordAsync(user, model.Password);
        if (!validPass)
        {
            ModelState.AddModelError(string.Empty, "Invalid administrator credentials.");
            return View(model);
        }

        try
        {
            await _emailService.GenerateAndSendOtpAsync(user, "AdminSignIn");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Admin Gmail OTP to {Email}", user.Email);
            ModelState.AddModelError(string.Empty, $"Unable to send Admin OTP email: {ex.Message}");
            return View(model);
        }

        TempData["InfoMessage"] = $"A 6-digit Admin verification OTP was sent to {user.Email}.";
        return RedirectToAction("VerifyOtp", "Account", new
        {
            userId = user.Id,
            purpose = "AdminSignIn",
            returnUrl = "/admin-portal"
        });
    }

    [Authorize(Roles = FoodConstants.Roles.Admin)]
    [HttpGet("/admin-portal")]
    [HttpGet("/Admin/Index")]
    public async Task<IActionResult> Index(string? userSearch, string? userRole)
    {
        await _expiryService.SyncExpiredRecordsAsync();

        var usersQuery = _db.Users
            .Where(u => u.Role != FoodConstants.Roles.Admin);

        if (!string.IsNullOrWhiteSpace(userRole) && !string.Equals(userRole, "All", StringComparison.OrdinalIgnoreCase))
        {
            usersQuery = usersQuery.Where(u => u.Role == userRole);
        }

        if (!string.IsNullOrWhiteSpace(userSearch))
        {
            string term = userSearch.Trim();
            usersQuery = usersQuery.Where(u =>
                u.FullName.Contains(term) ||
                (u.Email != null && u.Email.Contains(term)) ||
                (u.ShopName != null && u.ShopName.Contains(term)));
        }

        var users = await usersQuery.OrderByDescending(u => u.CreatedAt).ToListAsync();

        int totalUsers = await _db.Users.CountAsync(u => u.Role != FoodConstants.Roles.Admin);
        int activeShops = await _db.Users.CountAsync(u => u.Role == FoodConstants.Roles.Shopkeeper && u.IsActive);
        int totalRescued = await _db.Reservations
            .Where(r => r.Status == FoodConstants.ReservationStatus.Completed)
            .SumAsync(r => (int?)r.QuantityReserved) ?? 0;

        var pendingReports = await _db.ListingReports
            .Include(r => r.FoodListing)
            .ThenInclude(l => l.Shopkeeper)
            .Include(r => r.Reporter)
            .Where(r => r.Status == FoodConstants.ReportStatus.Pending)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var activeListings = await _db.FoodListings
            .Include(l => l.Shopkeeper)
            .Where(l => l.Status != FoodConstants.ListingStatus.Removed)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        // Monthly platform growth (last 6 months queried from SQL Server)
        var startMonth = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1).AddMonths(-5);
        var completedRows = await _db.Reservations
            .Where(r => r.Status == FoodConstants.ReservationStatus.Completed && r.CreatedAt >= startMonth)
            .Select(r => new { r.CreatedAt, r.QuantityReserved })
            .ToListAsync();

        var monthlyGrowth = Enumerable.Range(0, 6)
            .Select(i =>
            {
                var monthStart = startMonth.AddMonths(i);
                var count = completedRows
                    .Where(r => r.CreatedAt.Year == monthStart.Year && r.CreatedAt.Month == monthStart.Month)
                    .Sum(r => r.QuantityReserved);
                return new MonthlyGrowthPoint
                {
                    MonthLabel = monthStart.ToString("MMM yyyy"),
                    MealsRescued = count
                };
            })
            .ToList();

        // Category distribution across non-removed listings
        var categoryDistribution = FoodConstants.Categories
            .Select(cat => new CategoryCountPoint
            {
                Category = cat,
                Count = activeListings.Count(l => l.Category == cat)
            })
            .ToList();

        var vm = new AdminDashboardViewModel
        {
            TotalUsers = totalUsers,
            ActiveShops = activeShops,
            TotalFoodRescued = totalRescued,
            PendingReportsCount = pendingReports.Count,
            UserSearch = userSearch,
            UserRoleFilter = string.IsNullOrWhiteSpace(userRole) ? "All" : userRole,
            MonthlyGrowth = monthlyGrowth,
            CategoryDistribution = categoryDistribution,
            PendingReports = pendingReports,
            Users = users,
            ActiveListings = activeListings
        };

        return View(vm);
    }

    [Authorize(Roles = FoodConstants.Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserStatus(string userId)
    {
        var target = await _userManager.FindByIdAsync(userId);
        if (target == null || await _userManager.IsInRoleAsync(target, FoodConstants.Roles.Admin))
        {
            TempData["ErrorMessage"] = "User account cannot be modified.";
            return RedirectToAction(nameof(Index));
        }

        target.IsActive = !target.IsActive;
        await _userManager.UpdateAsync(target);

        TempData["SuccessMessage"] = $"{target.FullName}'s account is now {(target.IsActive ? "Active" : "Disabled")}.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = FoodConstants.Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveReport(int reportId)
    {
        var report = await _db.ListingReports.FindAsync(reportId);
        if (report == null) return NotFound();

        report.Status = FoodConstants.ReportStatus.Approved;
        report.ResolvedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Report dismissed and listing approved.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = FoodConstants.Roles.Admin)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveListing(int listingId)
    {
        var listing = await _db.FoodListings
            .Include(l => l.Reports)
            .FirstOrDefaultAsync(l => l.Id == listingId);

        if (listing == null) return NotFound();

        listing.Status = FoodConstants.ListingStatus.Removed;

        foreach (var rpt in listing.Reports.Where(r => r.Status == FoodConstants.ReportStatus.Pending))
        {
            rpt.Status = FoodConstants.ReportStatus.Removed;
            rpt.ResolvedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Listing \"{listing.Title}\" has been removed from the platform.";
        return RedirectToAction(nameof(Index));
    }
}
