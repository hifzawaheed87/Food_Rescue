using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FoodRescue.Models;

public class ListingReport
{
    public int Id { get; set; }

    public int FoodListingId { get; set; }

    [ForeignKey(nameof(FoodListingId))]
    public FoodListing FoodListing { get; set; } = null!;

    [Required]
    public string ReporterId { get; set; } = string.Empty;

    [ForeignKey(nameof(ReporterId))]
    public ApplicationUser Reporter { get; set; } = null!;

    [Required]
    [MaxLength(500)]
    public string Reason { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = FoodConstants.ReportStatus.Pending;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? ResolvedAt { get; set; }
}
