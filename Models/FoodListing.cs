using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FoodRescue.Models;

public class FoodListing
{
    public int Id { get; set; }

    [Required]
    [MaxLength(140)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(600)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(200)]
    public string DietaryFlags { get; set; } = string.Empty;

    [Column(TypeName = "decimal(10,2)")]
    public decimal OriginalPrice { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal DiscountedPrice { get; set; }

    public int TotalQuantity { get; set; }

    public int AvailableQuantity { get; set; }

    public DateTime PickupDeadline { get; set; }

    [Required]
    [MaxLength(300)]
    public string ImagePath { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = FoodConstants.ListingStatus.Active;

    [Required]
    public string ShopkeeperId { get; set; } = string.Empty;

    [ForeignKey(nameof(ShopkeeperId))]
    public ApplicationUser Shopkeeper { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<ListingReport> Reports { get; set; } = new List<ListingReport>();

    [NotMapped]
    public IEnumerable<string> DietaryTagList =>
        string.IsNullOrWhiteSpace(DietaryFlags)
            ? Enumerable.Empty<string>()
            : DietaryFlags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    [NotMapped]
    public int DiscountPercent =>
        OriginalPrice > 0
            ? (int)Math.Round(((OriginalPrice - DiscountedPrice) / OriginalPrice) * 100m)
            : 0;
}
