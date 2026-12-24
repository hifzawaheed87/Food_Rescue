using FoodRescue.Data;
using FoodRescue.Models;
using Microsoft.EntityFrameworkCore;

namespace FoodRescue.Services;

public interface IExpiryService
{
    Task SyncExpiredRecordsAsync();
}

public class ExpiryService : IExpiryService
{
    private readonly ApplicationDbContext _db;

    public ExpiryService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task SyncExpiredRecordsAsync()
    {
        var now = DateTime.Now;

        // 1. Mark active or sold-out listings whose pickup deadline has passed as Expired
        var expiredListings = await _db.FoodListings
            .Where(l => (l.Status == FoodConstants.ListingStatus.Active || l.Status == FoodConstants.ListingStatus.SoldOut)
                     && l.PickupDeadline <= now)
            .ToListAsync();

        if (expiredListings.Count > 0)
        {
            foreach (var listing in expiredListings)
            {
                listing.Status = FoodConstants.ListingStatus.Expired;
            }
        }

        // 2. Mark PendingPickup reservations past their listing's PickupDeadline as Expired
        //    (Updating Status fires trg_AfterReservationStatusUpdate in SQL Server)
        var expiredReservations = await _db.Reservations
            .Include(r => r.FoodListing)
            .Where(r => r.Status == FoodConstants.ReservationStatus.PendingPickup
                     && r.FoodListing.PickupDeadline <= now)
            .ToListAsync();

        if (expiredReservations.Count > 0)
        {
            bool useAppStockLogic = !_db.Database.IsSqlServer();
            foreach (var res in expiredReservations)
            {
                res.Status = FoodConstants.ReservationStatus.Expired;

                // SQL Server triggers (trg_AfterReservationStatusUpdate) do not run on SQLite
                if (useAppStockLogic)
                {
                    res.FoodListing.AvailableQuantity = Math.Min(
                        res.FoodListing.TotalQuantity,
                        res.FoodListing.AvailableQuantity + res.QuantityReserved);
                }
            }
        }

        if (expiredListings.Count > 0 || expiredReservations.Count > 0)
        {
            await _db.SaveChangesAsync();
        }
    }
}
