using FoodRescue.Data;
using FoodRescue.Models;
using FoodRescue.Models.ViewModels;
using FoodRescue.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Controllers;

[Authorize(Roles = FoodConstants.Roles.Shopkeeper)]
public class ShopkeeperController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFoodImageService _imageService;
    private readonly IExpiryService _expiryService;

    public ShopkeeperController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IFoodImageService imageService,
        IExpiryService expiryService)
    {
        _db = db;
        _userManager = userManager;
        _imageService = imageService;
        _expiryService = expiryService;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        await _expiryService.SyncExpiredRecordsAsync();
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        var myListings = await _db.FoodListings
            .Where(l => l.ShopkeeperId == shopkeeper.Id && l.Status != FoodConstants.ListingStatus.Removed)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();

        var myReservations = await _db.Reservations
            .Include(r => r.Customer)
            .Include(r => r.FoodListing)
            .Where(r => r.FoodListing.ShopkeeperId == shopkeeper.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var completedReservations = myReservations
            .Where(r => r.Status == FoodConstants.ReservationStatus.Completed)
            .ToList();

        // Real 7-day breakdown queried from completed reservations in SQL Server
        var startDay = DateTime.Today.AddDays(-6);
        var weeklyStats = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var day = startDay.AddDays(offset);
                var dayItems = completedReservations
                    .Where(r => (r.CompletedAt ?? r.CreatedAt).ToLocalTime().Date == day);
                return new DailyRescueStat
                {
                    DayLabel = day.ToString("ddd"),
                    MealsRescued = dayItems.Sum(r => r.QuantityReserved),
                    RevenueRecovered = dayItems.Sum(r => r.TotalCashDue)
                };
            })
            .ToList();

        var vm = new ShopkeeperDashboardViewModel
        {
            ShopName = shopkeeper.ShopName ?? shopkeeper.FullName,
            ShopAddress = shopkeeper.ShopAddress ?? string.Empty,
            TotalMealsRescued = completedReservations.Sum(r => r.QuantityReserved),
            ActiveListingsCount = myListings.Count(l => l.Status == FoodConstants.ListingStatus.Active && l.PickupDeadline > DateTime.Now),
            PendingPickupsCount = myReservations.Count(r => r.Status == FoodConstants.ReservationStatus.PendingPickup),
            RevenueRecovered = completedReservations.Sum(r => r.TotalCashDue),
            WeeklyStats = weeklyStats,
            Listings = myListings,
            Reservations = myReservations
        };

        return View(vm);
    }

    [HttpGet]
    public IActionResult CreateListing()
    {
        var defaultDeadline = DateTime.Now.AddHours(2);
        var vm = new FoodListingFormViewModel
        {
            PickupDeadline = new DateTime(defaultDeadline.Year, defaultDeadline.Month, defaultDeadline.Day, defaultDeadline.Hour, defaultDeadline.Minute, 0),
            SelectedDietaryFlags = new List<string> { "Halal" }
        };
        return View("UpsertListing", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateListing(FoodListingFormViewModel model)
    {
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        if (model.ImageFile == null || model.ImageFile.Length == 0)
        {
            ModelState.AddModelError(nameof(model.ImageFile), "Please upload a real food photo (.jpg, .png, or .webp).");
        }

        if (model.DiscountedPrice >= model.OriginalPrice)
        {
            ModelState.AddModelError(nameof(model.DiscountedPrice), "Discounted price must be lower than the original price.");
        }

        if (model.PickupDeadline <= DateTime.Now)
        {
            ModelState.AddModelError(nameof(model.PickupDeadline), "Pickup deadline must be in the future.");
        }

        if (!ModelState.IsValid)
        {
            return View("UpsertListing", model);
        }

        string savedPath;
        try
        {
            savedPath = await _imageService.SaveFoodImageAsync(model.ImageFile!);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.ImageFile), ex.Message);
            return View("UpsertListing", model);
        }

        var listing = new FoodListing
        {
            Title = model.Title.Trim(),
            Description = model.Description.Trim(),
            Category = model.Category,
            DietaryFlags = string.Join(",", model.SelectedDietaryFlags.Distinct()),
            OriginalPrice = model.OriginalPrice,
            DiscountedPrice = model.DiscountedPrice,
            TotalQuantity = model.TotalQuantity,
            AvailableQuantity = model.TotalQuantity,
            PickupDeadline = model.PickupDeadline,
            ImagePath = savedPath,
            Status = FoodConstants.ListingStatus.Active,
            ShopkeeperId = shopkeeper.Id,
            CreatedAt = DateTime.UtcNow
        };

        _db.FoodListings.Add(listing);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            _imageService.DeleteFoodImageIfExists(savedPath);
            ModelState.AddModelError(string.Empty, "Listing rejected by database validation. Ensure discounted price is less than original price and deadline is in the future.");
            return View("UpsertListing", model);
        }

        TempData["SuccessMessage"] = $"Published \"{listing.Title}\" to the FoodRescue marketplace.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditListing(int id)
    {
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        var listing = await _db.FoodListings
            .FirstOrDefaultAsync(l => l.Id == id && l.ShopkeeperId == shopkeeper.Id);

        if (listing == null) return NotFound();

        var vm = new FoodListingFormViewModel
        {
            Id = listing.Id,
            Title = listing.Title,
            Description = listing.Description,
            Category = listing.Category,
            SelectedDietaryFlags = listing.DietaryTagList.ToList(),
            OriginalPrice = listing.OriginalPrice,
            DiscountedPrice = listing.DiscountedPrice,
            TotalQuantity = listing.TotalQuantity,
            PickupDeadline = listing.PickupDeadline,
            ExistingImagePath = listing.ImagePath
        };

        return View("UpsertListing", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditListing(FoodListingFormViewModel model)
    {
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        if (!model.Id.HasValue) return NotFound();

        var listing = await _db.FoodListings
            .FirstOrDefaultAsync(l => l.Id == model.Id.Value && l.ShopkeeperId == shopkeeper.Id);

        if (listing == null) return NotFound();

        model.ExistingImagePath = listing.ImagePath;

        if (model.DiscountedPrice >= model.OriginalPrice)
        {
            ModelState.AddModelError(nameof(model.DiscountedPrice), "Discounted price must be lower than the original price.");
        }

        if (model.PickupDeadline <= DateTime.Now)
        {
            ModelState.AddModelError(nameof(model.PickupDeadline), "Pickup deadline must be in the future.");
        }

        int reservedAlready = listing.TotalQuantity - listing.AvailableQuantity;
        if (model.TotalQuantity < reservedAlready)
        {
            ModelState.AddModelError(nameof(model.TotalQuantity), $"Cannot reduce total quantity below already reserved count ({reservedAlready}).");
        }

        if (!ModelState.IsValid)
        {
            return View("UpsertListing", model);
        }

        if (model.ImageFile != null && model.ImageFile.Length > 0)
        {
            try
            {
                string newPath = await _imageService.SaveFoodImageAsync(model.ImageFile);
                _imageService.DeleteFoodImageIfExists(listing.ImagePath);
                listing.ImagePath = newPath;
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(nameof(model.ImageFile), ex.Message);
                return View("UpsertListing", model);
            }
        }

        listing.Title = model.Title.Trim();
        listing.Description = model.Description.Trim();
        listing.Category = model.Category;
        listing.DietaryFlags = string.Join(",", model.SelectedDietaryFlags.Distinct());
        listing.OriginalPrice = model.OriginalPrice;
        listing.DiscountedPrice = model.DiscountedPrice;
        listing.TotalQuantity = model.TotalQuantity;
        listing.AvailableQuantity = model.TotalQuantity - reservedAlready;
        listing.PickupDeadline = model.PickupDeadline;
        listing.Status = listing.AvailableQuantity > 0
            ? FoodConstants.ListingStatus.Active
            : FoodConstants.ListingStatus.SoldOut;

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Updated \"{listing.Title}\".";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteListing(int id)
    {
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        var listing = await _db.FoodListings
            .Include(l => l.Reservations)
            .FirstOrDefaultAsync(l => l.Id == id && l.ShopkeeperId == shopkeeper.Id);

        if (listing == null) return NotFound();

        bool hasPending = listing.Reservations.Any(r => r.Status == FoodConstants.ReservationStatus.PendingPickup);
        if (hasPending)
        {
            TempData["ErrorMessage"] = "Cannot delete a listing that still has pending customer pickups.";
            return RedirectToAction(nameof(Index));
        }

        if (listing.Reservations.Any())
        {
            // Keep historical reservation integrity by marking Removed
            listing.Status = FoodConstants.ListingStatus.Removed;
            await _db.SaveChangesAsync();
        }
        else
        {
            _imageService.DeleteFoodImageIfExists(listing.ImagePath);
            _db.FoodListings.Remove(listing);
            await _db.SaveChangesAsync();
        }

        TempData["SuccessMessage"] = "Listing removed.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> VerifyOtp(VerifyPickupOtpViewModel model)
    {
        var shopkeeper = await _userManager.GetUserAsync(User);
        if (shopkeeper == null) return Challenge();

        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please enter a valid 4-digit customer OTP.";
            return RedirectToAction(nameof(Index));
        }

        var reservation = await _db.Reservations
            .Include(r => r.FoodListing)
            .FirstOrDefaultAsync(r => r.Id == model.ReservationId && r.FoodListing.ShopkeeperId == shopkeeper.Id);

        if (reservation == null)
        {
            TempData["ErrorMessage"] = "Reservation not found for your shop.";
            return RedirectToAction(nameof(Index));
        }

        if (reservation.Status != FoodConstants.ReservationStatus.PendingPickup)
        {
            TempData["ErrorMessage"] = $"Reservation is already {reservation.Status}.";
            return RedirectToAction(nameof(Index));
        }

        if (!string.Equals(reservation.PickupOtp4Digit, model.OtpCode.Trim(), StringComparison.Ordinal))
        {
            TempData["ErrorMessage"] = "Incorrect 4-digit Pickup OTP. Please ask the customer to re-check their ticket.";
            return RedirectToAction(nameof(Index));
        }

        reservation.Status = FoodConstants.ReservationStatus.Completed;
        reservation.CompletedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();

        TempData["SuccessMessage"] = $"OTP verified! Pickup completed and Rs. {reservation.TotalCashDue:N0} cash collected.";
        return RedirectToAction(nameof(Index));
    }
}
