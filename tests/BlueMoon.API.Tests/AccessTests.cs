using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Tests;

/// <summary>Phân quyền (PBI-026) và thông báo tới cư dân.</summary>
[Collection("api")]
public sealed class AccessTests(ApiFixture api)
{
    [Theory(DisplayName = "TC-ACC-01 Chưa đăng nhập → 401")]
    [InlineData("/api/fee-charges")]
    [InlineData("/api/payments")]
    [InlineData("/api/vehicles")]
    [InlineData("/api/donation-campaigns")]
    [InlineData("/api/residents")]
    public async Task AnonymousIsRejected(string url) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await api.Anonymous.GetAsync(url)).StatusCode);

    [Fact(DisplayName = "TC-ACC-02 Kế toán xem được xe nhưng không đăng ký, không mở đợt quyên góp")]
    public async Task AccountantLimits()
    {
        Assert.Equal(HttpStatusCode.OK, (await api.Accountant.GetAsync("/api/vehicles?page=1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Accountant.PostAsJsonAsync("/api/vehicles", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await api.Accountant.PostAsJsonAsync("/api/donation-campaigns", new { })).StatusCode);
    }

    [Fact(DisplayName = "TC-ACC-03 Cư dân chỉ thấy khoản của căn mình, không vào được API nhân viên, nhận thông báo khi nộp tiền")]
    public async Task ResidentScope()
    {
        var mine = await api.NewApartment();
        var other = await api.NewApartment();
        var myCharge = await api.NewCharge(mine.Id, 10_000m);
        await api.NewCharge(other.Id, 20_000m);
        await using var db = api.NewDbContext();
        var household = await db.Households.SingleAsync(h => h.ApartmentId == mine.Id);
        var user = ApiFixture.NewUser($"cudan{api.Next()}", Roles.Resident, household.Id);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var resident = api.ClientFor(user);

        await api.Pay(mine.Id, myCharge, 10_000m);

        var charges = await ApiFixture.Json(await resident.GetAsync("/api/portal/charges"));
        Assert.Equal(myCharge, Assert.Single(charges.EnumerateArray()).GetProperty("id").GetInt32());
        Assert.Equal(HttpStatusCode.Forbidden, (await resident.GetAsync("/api/fee-charges")).StatusCode);
        Assert.True(await db.Notifications.AnyAsync(n => n.RecipientUserId == user.Id && n.Type == "PaymentReceived"));
    }
}
