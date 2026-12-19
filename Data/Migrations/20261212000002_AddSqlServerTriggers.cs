using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FoodRescue.Data.Migrations
{
    public partial class AddSqlServerTriggers : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER trg_AfterReservationInsert
ON dbo.Reservations
AFTER INSERT
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM dbo.FoodListings fl
        INNER JOIN (
            SELECT FoodListingId, SUM(QuantityReserved) AS TotalNewQty
            FROM inserted
            GROUP BY FoodListingId
        ) ins ON fl.Id = ins.FoodListingId
        WHERE fl.AvailableQuantity < ins.TotalNewQty
           OR fl.Status <> 'Active'
           OR fl.PickupDeadline <= GETDATE()
    )
    BEGIN
        RAISERROR('Insufficient available stock or listing is no longer active.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    UPDATE fl
    SET
        fl.AvailableQuantity = fl.AvailableQuantity - ins.TotalNewQty,
        fl.Status = CASE
            WHEN (fl.AvailableQuantity - ins.TotalNewQty) <= 0 THEN 'SoldOut'
            ELSE fl.Status
        END
    FROM dbo.FoodListings fl
    INNER JOIN (
        SELECT FoodListingId, SUM(QuantityReserved) AS TotalNewQty
        FROM inserted
        GROUP BY FoodListingId
    ) ins ON fl.Id = ins.FoodListingId;
END;
");

            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER trg_AfterReservationStatusUpdate
ON dbo.Reservations
AFTER UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT UPDATE(Status)
        RETURN;

    UPDATE fl
    SET
        fl.AvailableQuantity = CASE
            WHEN (fl.AvailableQuantity + rel.RestoredQty) > fl.TotalQuantity THEN fl.TotalQuantity
            ELSE (fl.AvailableQuantity + rel.RestoredQty)
        END,
        fl.Status = CASE
            WHEN fl.Status = 'SoldOut' AND fl.PickupDeadline > GETDATE() THEN 'Active'
            ELSE fl.Status
        END
    FROM dbo.FoodListings fl
    INNER JOIN (
        SELECT i.FoodListingId, SUM(i.QuantityReserved) AS RestoredQty
        FROM inserted i
        INNER JOIN deleted d ON i.Id = d.Id
        WHERE d.Status = 'PendingPickup'
          AND i.Status IN ('Cancelled', 'Expired')
        GROUP BY i.FoodListingId
    ) rel ON fl.Id = rel.FoodListingId;
END;
");

            migrationBuilder.Sql(@"
CREATE OR ALTER TRIGGER trg_PreventInvalidListing
ON dbo.FoodListings
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    IF EXISTS (
        SELECT 1
        FROM inserted
        WHERE DiscountedPrice >= OriginalPrice
           OR DiscountedPrice <= 0
           OR OriginalPrice <= 0
    )
    BEGIN
        RAISERROR('DiscountedPrice must be positive and strictly less than OriginalPrice.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;

    IF EXISTS (
        SELECT 1
        FROM inserted i
        LEFT JOIN deleted d ON i.Id = d.Id
        WHERE (d.Id IS NULL OR (d.Status <> 'Active' AND i.Status = 'Active') OR i.PickupDeadline <> d.PickupDeadline)
          AND i.Status = 'Active'
          AND i.PickupDeadline <= GETDATE()
    )
    BEGIN
        RAISERROR('PickupDeadline must be in the future for active listings.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END;
END;
");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_AfterReservationInsert;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_AfterReservationStatusUpdate;");
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_PreventInvalidListing;");
        }
    }
}
