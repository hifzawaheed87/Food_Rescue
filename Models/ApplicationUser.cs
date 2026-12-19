using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace FoodRescue.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Role { get; set; } = FoodConstants.Roles.Customer;

    [MaxLength(150)]
    public string? ShopName { get; set; }

    [MaxLength(250)]
    public string? ShopAddress { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<FoodListing> Listings { get; set; } = new List<FoodListing>();
    public ICollection<Reservation> Reservations { get; set; } = new List<Reservation>();
    public ICollection<ListingReport> Reports { get; set; } = new List<ListingReport>();
}
