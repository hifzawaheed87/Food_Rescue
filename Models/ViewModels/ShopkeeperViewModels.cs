using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace FoodRescue.Models.ViewModels;

public class DailyRescueStat
{
    public string DayLabel { get; set; } = string.Empty;
    public int MealsRescued { get; set; }
    public decimal RevenueRecovered { get; set; }
}

public class ShopkeeperDashboardViewModel
{
    public string ShopName { get; set; } = string.Empty;
    public string ShopAddress { get; set; } = string.Empty;
    public int TotalMealsRescued { get; set; }
    public int ActiveListingsCount { get; set; }
    public int PendingPickupsCount { get; set; }
    public decimal RevenueRecovered { get; set; }
    public List<DailyRescueStat> WeeklyStats { get; set; } = new();
    public List<FoodListing> Listings { get; set; } = new();
    public List<Reservation> Reservations { get; set; } = new();
}

public class FoodListingFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "Food name is required.")]
    [MaxLength(140)]
    [Display(Name = "Food Name")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Short description is required.")]
    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public string Category { get; set; } = "Bakery";

    public List<string> SelectedDietaryFlags { get; set; } = new();

    [Required]
    [Range(1, 100000, ErrorMessage = "Original price must be greater than 0.")]
    [Display(Name = "Original Price (Rs.)")]
    public decimal OriginalPrice { get; set; }

    [Required]
    [Range(1, 100000, ErrorMessage = "Discounted price must be greater than 0.")]
    [Display(Name = "Discounted Price (Rs.)")]
    public decimal DiscountedPrice { get; set; }

    [Required]
    [Range(1, 500, ErrorMessage = "Quantity must be at least 1.")]
    [Display(Name = "Available Quantity")]
    public int TotalQuantity { get; set; } = 1;

    [Required]
    [Display(Name = "Pickup Deadline")]
    public DateTime PickupDeadline { get; set; }

    [Display(Name = "Food Image (.jpg, .png, .webp)")]
    public IFormFile? ImageFile { get; set; }

    public string? ExistingImagePath { get; set; }
}

public class VerifyPickupOtpViewModel
{
    [Required]
    public int ReservationId { get; set; }

    [Required(ErrorMessage = "Enter the 4-digit customer OTP.")]
    [StringLength(4, MinimumLength = 4, ErrorMessage = "OTP must be 4 digits.")]
    [RegularExpression(@"^\d{4}$", ErrorMessage = "Enter a valid 4-digit OTP.")]
    public string OtpCode { get; set; } = string.Empty;
}
