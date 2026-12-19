namespace FoodRescue.Models;

public static class FoodConstants
{
    public static class Roles
    {
        public const string Customer = "Customer";
        public const string Shopkeeper = "Shopkeeper";
        public const string Admin = "Admin";
    }

    public static class ListingStatus
    {
        public const string Active = "Active";
        public const string SoldOut = "SoldOut";
        public const string Expired = "Expired";
        public const string Removed = "Removed";
    }

    public static class ReservationStatus
    {
        public const string PendingPickup = "PendingPickup";
        public const string Completed = "Completed";
        public const string Expired = "Expired";
        public const string Cancelled = "Cancelled";
    }

    public static class ReportStatus
    {
        public const string Pending = "Pending";
        public const string Approved = "Approved";
        public const string Removed = "Removed";
    }

    public static readonly string[] Categories =
    {
        "Bakery",
        "Meals",
        "Fast Food",
        "Desserts",
        "Groceries"
    };

    public static readonly string[] DietaryOptions =
    {
        "Vegetarian",
        "Halal",
        "Nut-Free",
        "Gluten-Free",
        "Dairy-Free"
    };
}
