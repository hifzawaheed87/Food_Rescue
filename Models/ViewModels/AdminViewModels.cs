namespace FoodRescue.Models.ViewModels;

public class MonthlyGrowthPoint
{
    public string MonthLabel { get; set; } = string.Empty;
    public int MealsRescued { get; set; }
}

public class CategoryCountPoint
{
    public string Category { get; set; } = string.Empty;
    public int Count { get; set; }
}

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int ActiveShops { get; set; }
    public int TotalFoodRescued { get; set; }
    public int PendingReportsCount { get; set; }

    public string? UserSearch { get; set; }
    public string? UserRoleFilter { get; set; }

    public List<MonthlyGrowthPoint> MonthlyGrowth { get; set; } = new();
    public List<CategoryCountPoint> CategoryDistribution { get; set; } = new();

    public List<ListingReport> PendingReports { get; set; } = new();
    public List<ApplicationUser> Users { get; set; } = new();
    public List<FoodListing> ActiveListings { get; set; } = new();
}
