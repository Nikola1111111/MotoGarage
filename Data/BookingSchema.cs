using Microsoft.EntityFrameworkCore;

namespace MotoGarage.Data;

public static class BookingSchema
{
    public static async Task UpgradeAsync(AppDb db)
    {
        if (!db.Database.IsSqlServer())
            return;

        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = 'MotoGarage.BookingSchema',
                @LockMode = 'Exclusive', @LockOwner = 'Transaction';
            IF @result < 0 THROW 51000, 'Could not lock the MotoGarage schema upgrade.', 1;

            IF COL_LENGTH('dbo.MaintenanceEntries', 'Motorcycle') IS NULL
                ALTER TABLE dbo.MaintenanceEntries ADD Motorcycle nvarchar(100) NULL;

            IF COL_LENGTH('dbo.MaintenanceEntries', 'PreferredDate') IS NULL
                ALTER TABLE dbo.MaintenanceEntries ADD PreferredDate date NULL;

            IF COL_LENGTH('dbo.MaintenanceEntries', 'ScheduledAt') IS NULL
                ALTER TABLE dbo.MaintenanceEntries ADD ScheduledAt datetime2 NULL;

            IF OBJECT_ID('dbo.CK_Maintenance_Status', 'C') IS NOT NULL
            BEGIN
                ALTER TABLE dbo.MaintenanceEntries DROP CONSTRAINT CK_Maintenance_Status;
                ALTER TABLE dbo.MaintenanceEntries ADD CONSTRAINT CK_Booking_Status
                    CHECK (Status BETWEEN 1 AND 4);
            END
            """);
        await transaction.CommitAsync();
    }
}
