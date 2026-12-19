using FoodRescue.Data;
using FoodRescue.Models;
using FoodRescue.Models.ViewModels;
using FoodRescue.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IExpiryService _expiryService;

    public HomeController(ApplicationDbContext db, IExpiryService expiryService)
    {
        _db = db;
        _expiryService = expiryService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? category, string[]? dietary)
    {
        await _expiryService.SyncExpiredRecordsAsync();

        var now = DateTime.Now;
        var activeQuery = _db.FoodListings
            .Include(l => l.Shopkeeper)
            .Where(l => l.Status == FoodConstants.ListingStatus.Active
                     && l.AvailableQuantity > 0
                     && l.PickupDeadline > now
                     && l.Shopkeeper.IsActive);

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
        {
            activeQuery = activeQuery.Where(l => l.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            activeQuery = activeQuery.Where(l =>
                l.Title.Contains(term) ||
                l.Description.Contains(term) ||
                (l.Shopkeeper.ShopName != null && l.Shopkeeper.ShopName.Contains(term)));
        }

        var list = await activeQuery
            .OrderBy(l => l.PickupDeadline)
            .ToListAsync();

        var dietaryFilters = (dietary ?? Array.Empty<string>())
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (dietaryFilters.Count > 0)
        {
            list = list
                .Where(l => dietaryFilters.All(flag =>
                    l.DietaryTagList.Contains(flag, StringComparer.OrdinalIgnoreCase)))
                .ToList();
        }

        var urgentThreshold = now.AddMinutes(90);
        var urgentListings = await _db.FoodListings
            .Include(l => l.Shopkeeper)
            .Where(l => l.Status == FoodConstants.ListingStatus.Active
                     && l.AvailableQuantity > 0
                     && l.PickupDeadline > now
                     && l.PickupDeadline <= urgentThreshold
                     && l.Shopkeeper.IsActive)
            .OrderBy(l => l.PickupDeadline)
            .Take(3)
            .ToListAsync();

        var partnerShopCount = await _db.Users
            .CountAsync(u => u.Role == FoodConstants.Roles.Shopkeeper && u.IsActive);

        var totalMealsRescued = await _db.Reservations
            .Where(r => r.Status == FoodConstants.ReservationStatus.Completed)
            .SumAsync(r => (int?)r.QuantityReserved) ?? 0;

        var vm = new HomeIndexViewModel
        {
            Filter = new MarketplaceFilterViewModel
            {
                Search = search,
                Category = string.IsNullOrWhiteSpace(category) ? "All" : category,
                Dietary = dietaryFilters
            },
            UrgentListings = urgentListings,
            Listings = list,
            PartnerShopCount = partnerShopCount,
            TotalMealsRescued = totalMealsRescued
        };

        return View(vm);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View();
    }
}
