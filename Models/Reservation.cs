using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FoodRescue.Models;

public class Reservation
{
    public int Id { get; set; }

    [Required]
    public string CustomerId { get; set; } = string.Empty;

    [ForeignKey(nameof(CustomerId))]
    public ApplicationUser Customer { get; set; } = null!;

    public int FoodListingId { get; set; }

    [ForeignKey(nameof(FoodListingId))]
    public FoodListing FoodListing { get; set; } = null!;

    public int QuantityReserved { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal UnitPriceAtBooking { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal TotalCashDue { get; set; }

    [Required]
    [StringLength(4, MinimumLength = 4)]
    public string PickupOtp4Digit { get; set; } = string.Empty;

    [Required]
    [MaxLength(25)]
    public string Status { get; set; } = FoodConstants.ReservationStatus.PendingPickup;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CompletedAt { get; set; }
}
