using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Tests;

/// <summary>Quy tắc "chỉ được có một" phải đúng cả khi nhiều người thao tác cùng lúc (BUG-04).</summary>
[Collection("api")]
public sealed class UniquenessTests(ApiFixture api)
{
    private static async Task<int> CreatedCount(IEnumerable<Task<HttpResponseMessage>> requests)
    {
        var responses = await Task.WhenAll(requests);
        Assert.All(responses, r => Assert.True(r.StatusCode is HttpStatusCode.Created or HttpStatusCode.Conflict, $"{r.StatusCode}"));
        return responses.Count(r => r.StatusCode == HttpStatusCode.Created);
    }

    [Fact(DisplayName = "TC-UNI-01 Nhiều người cùng tạo đợt thu một tháng → chỉ một đợt (BUG-04)")]
    public async Task OneCollectionPerMonth()
    {
        var year = 2090;
        var created = await CreatedCount(Enumerable.Range(0, 8).Select(i =>
            api.Accountant.PostAsJsonAsync("/api/feecollections", new { name = $"Đợt {i}", month = 5, year })));
        Assert.Equal(1, created);
    }

    [Fact(DisplayName = "TC-UNI-02 Nhiều người cùng thêm hộ vào một căn → chỉ một hộ đang ở (BUG-04)")]
    public async Task OneActiveHouseholdPerApartment()
    {
        var n = api.Next();
        var apartmentId = await ApiFixture.PostId(api.Admin, "/api/apartments",
            new { apartmentCode = $"U-{n}", building = "U", floor = 1, area = 50, status = "Available" });
        var created = await CreatedCount(Enumerable.Range(0, 8).Select(i =>
            api.Admin.PostAsJsonAsync("/api/households", new { householdCode = $"HK-U{n}-{i}", apartmentId })));
        Assert.Equal(1, created);
    }

    [Fact(DisplayName = "TC-UNI-03 Nhiều người cùng thêm chủ hộ → chỉ một chủ hộ (BUG-04)")]
    public async Task OneHeadPerHousehold()
    {
        var apartment = await api.NewApartment(residents: 0);
        await using var db = api.NewDbContext();
        var household = await db.Households.SingleAsync(h => h.ApartmentId == apartment.Id);
        var created = await CreatedCount(Enumerable.Range(0, 8).Select(i =>
            api.Admin.PostAsJsonAsync("/api/residents", new
            {
                householdId = household.Id, fullName = $"Chủ hộ {i}", identityNumber = $"{api.Next():000000000000}",
                dateOfBirth = "1990-01-01", gender = "Nam", phoneNumber = "0900000000", relationship = "Chủ hộ",
                isHouseholdHead = true, status = "Active"
            })));
        Assert.Equal(1, created);
    }
}
