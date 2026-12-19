using System.ComponentModel.DataAnnotations;

namespace FoodRescue.Models.ViewModels;

public class MarketplaceFilterViewModel
{
    public string? Search { get; set; }
    public string? Category { get; set; }
    public List<string> Dietary { get; set; } = new();
}

public class HomeIndexViewModel
{
    public MarketplaceFilterViewModel Filter { get; set; } = new();
    public List<FoodListing> UrgentListings { get; set; } = new();
    public List<FoodListing> Listings { get; set; } = new();
    public int PartnerShopCount { get; set; }
    public int TotalMealsRescued { get; set; }
}

public class CustomerBrowseViewModel
{
    public string CustomerName { get; set; } = string.Empty;
    public MarketplaceFilterViewModel Filter { get; set; } = new();
    public List<FoodListing> Listings { get; set; } = new();
    public int PendingReservationsCount { get; set; }
}

public class CustomerReservationsViewModel
{
    public string CustomerName { get; set; } = string.Empty;
    public List<Reservation> ActiveReservations { get; set; } = new();
    public List<Reservation> HistoryReservations { get; set; } = new();
}

public class ReserveFoodViewModel
{
    [Required]
    public int FoodListingId { get; set; }

    [Required]
    [Range(1, 50, ErrorMessage = "Please reserve between 1 and 50 portions.")]
    public int Quantity { get; set; } = 1;
}

public class ReportListingViewModel
{
    [Required]
    public int FoodListingId { get; set; }

    [Required(ErrorMessage = "Please describe the issue with this listing.")]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;
}
