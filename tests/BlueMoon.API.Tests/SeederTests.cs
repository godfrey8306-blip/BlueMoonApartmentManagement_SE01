using BlueMoon.API.Data;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BlueMoon.API.Tests;

/// <summary>Dữ liệu demo phải nhất quán và có đủ tình huống. Chạy trên database riêng, tự xóa khi xong.</summary>
[Collection("api")]
public sealed class SeederTests(ApiFixture api)
{
    [Fact(DisplayName = "TC-SEED-01 Dữ liệu mẫu khớp sổ sách và ba căn demo đúng tình huống")]
    public async Task DemoData()
    {
        string connection;
        await using (var source = api.NewDbContext())
            connection = new NpgsqlConnectionStringBuilder(source.Database.GetConnectionString())
                { Database = $"bluemoon_test_seed_{Guid.NewGuid():N}" }.ConnectionString;
        await using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connection).Options);
        try
        {
            await db.Database.MigrateAsync();
            await DevDataSeeder.RunAsync(db, new PasswordHasher(), reset: false, targetResidents: 120);
            db.ChangeTracker.Clear();

            Assert.Equal(48, await db.Apartments.CountAsync());
            Assert.Equal(4, await db.FeeCollections.CountAsync());
            Assert.Equal(0, await db.FeeCharges.CountAsync(c => c.PaidAmount != (c.PaymentDetails.Sum(d => (decimal?)d.Amount) ?? 0m)));
            Assert.Equal(0, await db.Payments.CountAsync(p => p.TotalAmount != p.PaymentDetails.Sum(d => d.Amount)));

            var today = VnClock.Today;
            var month = VnClock.StartOfMonth(today.Year, today.Month);
            async Task<decimal> Overdue(string code) => await db.FeeCharges
                .Where(c => c.Apartment!.ApartmentCode == code && c.DueDate < today)
                .SumAsync(c => c.Amount - c.PaidAmount);

            Assert.True(await Overdue("A-0101") > 0);
            Assert.True(await db.FeeNotices.AnyAsync(n => n.Apartment!.ApartmentCode == "A-0101" && n.Type == "Reminder"));
            Assert.Equal(0m, await Overdue("A-0102"));
            Assert.Equal(2, await db.Vehicles.CountAsync(v => v.Apartment!.ApartmentCode == "A-0102" && v.EndDate == null));
            Assert.True(await db.FeeCharges.AnyAsync(c => c.Apartment!.ApartmentCode == "A-0103" && c.Status == "PartiallyPaid"));
            Assert.True(await db.Vehicles.AnyAsync(v => v.Apartment!.ApartmentCode == "A-0103" && v.EndDate < month));
            Assert.True(await db.Residents.AnyAsync(r => r.Household!.Apartment!.ApartmentCode == "A-0103" && r.Status == "TemporaryResident"));
            foreach (var username in new[] { "admin", "ketoan", "hk-a0101", "hk-a0102", "hk-a0103" })
                Assert.True(await db.Users.AnyAsync(u => u.Username == username), username);

            Assert.Equal([4000m, 4500m], await db.FeeCharges.Where(c => c.FeeCategory!.Code == "PDV")
                .Select(c => c.UnitPrice).Distinct().OrderBy(p => p).ToListAsync());
            Assert.False(await db.FeeCharges.AnyAsync(c => c.FeeCategory!.CalculationMethod == "ProviderBill" &&
                c.FeeCollection!.Month == today.Month && c.FeeCollection.Year == today.Year));
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();
            await db.Database.EnsureDeletedAsync();
        }
    }
}
