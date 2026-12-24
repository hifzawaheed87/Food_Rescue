using System.Security.Cryptography;
using FoodRescue.Data;
using FoodRescue.Models;
using FoodRescue.Models.ViewModels;
using FoodRescue.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Controllers;

[Authorize(Roles = FoodConstants.Roles.Customer)]
public class CustomerController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IExpiryService _expiryService;

    public CustomerController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IExpiryService expiryService)
    {
        _db = db;
        _userManager = userManager;
        _expiryService = expiryService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? category, string[]? dietary)
    {
        await _expiryService.SyncExpiredRecordsAsync();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var now = DateTime.Now;
        var query = _db.FoodListings
            .Include(l => l.Shopkeeper)
            .Where(l => l.Status != FoodConstants.ListingStatus.Removed && l.Shopkeeper.IsActive);

        if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(l => l.Category == category);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            string term = search.Trim();
            query = query.Where(l =>
                l.Title.Contains(term) ||
                l.Description.Contains(term) ||
                (l.Shopkeeper.ShopName != null && l.Shopkeeper.ShopName.Contains(term)));
        }

        var allItems = await query.ToListAsync();

        var dietaryFilters = (dietary ?? Array.Empty<string>())
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (dietaryFilters.Count > 0)
        {
            allItems = allItems
                .Where(l => dietaryFilters.All(flag =>
                    l.DietaryTagList.Contains(flag, StringComparer.OrdinalIgnoreCase)))
                .ToList();
        }

        // Prioritize active items closest to PickupDeadline; unavailable/expired go last
        var ordered = allItems
            .OrderByDescending(l => l.Status == FoodConstants.ListingStatus.Active && l.AvailableQuantity > 0 && l.PickupDeadline > now)
            .ThenBy(l => l.PickupDeadline)
            .ToList();

        int pendingCount = await _db.Reservations
            .CountAsync(r => r.CustomerId == user.Id && r.Status == FoodConstants.ReservationStatus.PendingPickup);

        var vm = new CustomerBrowseViewModel
        {
            CustomerName = user.FullName,
            Filter = new MarketplaceFilterViewModel
            {
                Search = search,
                Category = string.IsNullOrWhiteSpace(category) ? "All" : category,
                Dietary = dietaryFilters
            },
            Listings = ordered,
            PendingReservationsCount = pendingCount
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reserve(ReserveFoodViewModel model)
    {
        await _expiryService.SyncExpiredRecordsAsync();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please select a valid reservation quantity.";
            return RedirectToAction(nameof(Index));
        }

        var listing = await _db.FoodListings
            .Include(l => l.Shopkeeper)
            .FirstOrDefaultAsync(l => l.Id == model.FoodListingId);

        if (listing == null || listing.Status != FoodConstants.ListingStatus.Active || listing.PickupDeadline <= DateTime.Now)
        {
            TempData["ErrorMessage"] = "This listing is no longer available for reservation.";
            return RedirectToAction(nameof(Index));
        }

        if (listing.AvailableQuantity < model.Quantity)
        {
            TempData["ErrorMessage"] = $"Only {listing.AvailableQuantity} portion(s) remaining.";
            return RedirectToAction(nameof(Index));
        }

        string pickupOtp = RandomNumberGenerator.GetInt32(1000, 10000).ToString("D4");

        var reservation = new Reservation
        {
            CustomerId = user.Id,
            FoodListingId = listing.Id,
            QuantityReserved = model.Quantity,
            UnitPriceAtBooking = listing.DiscountedPrice,
            TotalCashDue = listing.DiscountedPrice * model.Quantity,
            PickupOtp4Digit = pickupOtp,
            Status = FoodConstants.ReservationStatus.PendingPickup,
            CreatedAt = DateTime.UtcNow
        };

        _db.Reservations.Add(reservation);

        // SQL Server triggers (trg_AfterReservationInsert) do not run on SQLite,
        // so decrement AvailableQuantity and mark SoldOut in application code when not on SQL Server.
        if (!_db.Database.IsSqlServer())
        {
            listing.AvailableQuantity -= model.Quantity;
            if (listing.AvailableQuantity <= 0)
            {
                listing.AvailableQuantity = 0;
                listing.Status = FoodConstants.ListingStatus.SoldOut;
            }
        }

        try
        {
            // trg_AfterReservationInsert decrements AvailableQuantity & sets SoldOut if 0 on SQL Server
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Reserved {model.Quantity}x {listing.Title}! Your 4-Digit Pickup OTP is {pickupOtp}. Pay Rs. {reservation.TotalCashDue:N0} cash at the counter.";
        }
        catch (DbUpdateException)
        {
            TempData["ErrorMessage"] = "Unable to complete reservation because stock changed. Please refresh and try again.";
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction(nameof(Reservations));
    }

    [HttpGet]
    public async Task<IActionResult> Reservations()
    {
        await _expiryService.SyncExpiredRecordsAsync();
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var myReservations = await _db.Reservations
            .Include(r => r.FoodListing)
            .ThenInclude(l => l.Shopkeeper)
            .Where(r => r.CustomerId == user.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var vm = new CustomerReservationsViewModel
        {
            CustomerName = user.FullName,
            ActiveReservations = myReservations
                .Where(r => r.Status == FoodConstants.ReservationStatus.PendingPickup)
                .ToList(),
            HistoryReservations = myReservations
                .Where(r => r.Status != FoodConstants.ReservationStatus.PendingPickup)
                .ToList()
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelReservation(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var reservation = await _db.Reservations
            .Include(r => r.FoodListing)
            .FirstOrDefaultAsync(r => r.Id == id && r.CustomerId == user.Id);

        if (reservation == null || reservation.Status != FoodConstants.ReservationStatus.PendingPickup)
        {
            TempData["ErrorMessage"] = "Only pending pickups can be cancelled.";
            return RedirectToAction(nameof(Reservations));
        }

        reservation.Status = FoodConstants.ReservationStatus.Cancelled;

        // SQL Server triggers (trg_AfterReservationStatusUpdate) do not run on SQLite,
        // so restore AvailableQuantity and reactivate SoldOut listings in application code.
        if (!_db.Database.IsSqlServer())
        {
            reservation.FoodListing.AvailableQuantity = Math.Min(
                reservation.FoodListing.TotalQuantity,
                reservation.FoodListing.AvailableQuantity + reservation.QuantityReserved);

            if (reservation.FoodListing.Status == FoodConstants.ListingStatus.SoldOut
                && reservation.FoodListing.PickupDeadline > DateTime.Now)
            {
                reservation.FoodListing.Status = FoodConstants.ListingStatus.Active;
            }
        }

        // trg_AfterReservationStatusUpdate restores AvailableQuantity in SQL Server
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Reservation cancelled and stock released back to the shop.";
        return RedirectToAction(nameof(Reservations));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReportListing(ReportListingViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please provide a valid reason for reporting this listing.";
            return RedirectToAction(nameof(Index));
        }

        bool exists = await _db.FoodListings.AnyAsync(l => l.Id == model.FoodListingId);
        if (!exists)
        {
            TempData["ErrorMessage"] = "Listing not found.";
            return RedirectToAction(nameof(Index));
        }

        _db.ListingReports.Add(new ListingReport
        {
            FoodListingId = model.FoodListingId,
            ReporterId = user.Id,
            Reason = model.Reason.Trim(),
            Status = FoodConstants.ReportStatus.Pending,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Thank you. Your report has been submitted for moderation review.";
        return RedirectToAction(nameof(Index));
    }
}
