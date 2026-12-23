using System.Net;
using System.Net.Http.Json;
using BlueMoon.API.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Tests;

[Collection("api")]
public sealed class DonationTests(ApiFixture api)
{
    private static string Day(int offset) => VnClock.Today.AddDays(offset).ToString("yyyy-MM-dd");

    private async Task<int> NewCampaign() =>
        await ApiFixture.PostId(api.Admin, "/api/donation-campaigns", new
        {
            feeCategoryId = await api.NewCategory(0m, "Voluntary"),
            name = $"Đợt quyên góp {api.Next()}", purpose = "Test", startDate = Day(-5), endDate = Day(5)
        });

    private Task<HttpResponseMessage> Donate(int campaign, int apartmentId, decimal amount, string day) =>
        api.Accountant.PostAsJsonAsync($"/api/donation-campaigns/{campaign}/donations",
            new { apartmentId, amount, donatedOn = day, paymentMethod = "Tiền mặt" });

    [Fact(DisplayName = "TC-DON-01 Tổng hợp đúng số tiền, số lượt, số căn; không sinh công nợ")]
    public async Task Totals()
    {
        var first = await api.NewApartment();
        var second = await api.NewApartment();
        var campaign = await NewCampaign();

        await Donate(campaign, first.Id, 50_000m, Day(0));
        await Donate(campaign, first.Id, 20_000m, Day(-1));
        await Donate(campaign, second.Id, 100_000m, Day(-5));

        var summary = await ApiFixture.Json(await api.Accountant.GetAsync($"/api/donation-campaigns/{campaign}"));
        Assert.Equal(170_000m, summary.GetProperty("totalAmount").GetDecimal());
        Assert.Equal(3, summary.GetProperty("donationCount").GetInt32());
        Assert.Equal(2, summary.GetProperty("apartmentCount").GetInt32());
        await using var db = api.NewDbContext();
        Assert.False(await db.FeeCharges.AnyAsync(c => c.ApartmentId == first.Id));
    }

    [Theory(DisplayName = "TC-DON-02 Số tiền hoặc ngày không hợp lệ bị từ chối")]
    [InlineData(0, 0)]
    [InlineData(10_000, 1)]   // tương lai
    [InlineData(10_000, -6)]  // trước ngày mở đợt
    public async Task InvalidDonation(double amount, int dayOffset)
    {
        var apartment = await api.NewApartment();
        var response = await Donate(await NewCampaign(), apartment.Id, (decimal)amount, Day(dayOffset));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "TC-DON-03 Khoản tự nguyện không lập được thành khoản phải thu")]
    public async Task VoluntaryIsNeverDebt()
    {
        var apartment = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(0m, "Voluntary");

        var single = await api.Accountant.PostAsJsonAsync("/api/fee-charges",
            new { feeCollectionId = collection.Id, apartmentId = apartment.Id, feeCategoryId = category, quantity = 1 });
        var bulk = await api.Accountant.PostAsJsonAsync("/api/fee-charges/generate",
            new { feeCollectionId = collection.Id, feeCategoryId = category });

        Assert.Equal(HttpStatusCode.Conflict, single.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, bulk.StatusCode);
    }
}
