using System.Net;
using System.Net.Http.Json;

namespace BlueMoon.API.Tests;

[Collection("api")]
public sealed class VehicleTests(ApiFixture api)
{
    [Fact(DisplayName = "TC-VEH-01 Cùng biển số viết khác kiểu không đăng ký được hai lần")]
    public async Task DuplicatePlate()
    {
        var apartment = await api.NewApartment();
        var number = $"{api.Next():00000}";
        await api.NewVehicle(apartment.Id, "Car", $"30k-{number[..3]}.{number[3..]}", "2026-01-01");

        var response = await api.Admin.PostAsJsonAsync("/api/vehicles",
            new { apartmentId = apartment.Id, vehicleType = "Car", licensePlate = $"30K{number}", startDate = "2026-06-01" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory(DisplayName = "TC-VEH-02 Phí theo ngày gửi so với kỳ thu (giá trị biên)")]
    [InlineData(1, 0, null, null, 1)]     // bắt đầu đúng ngày đầu kỳ
    [InlineData(1, 1, null, null, 0)]     // bắt đầu tháng sau
    [InlineData(1, -3, 1, 0, 1)]          // ngừng đúng ngày đầu kỳ → vẫn tính
    [InlineData(1, -3, 28, -1, 0)]        // ngừng từ tháng trước
    public async Task ChargedOnlyWhileParked(int startDay, int startOffset, int? endDay, int? endOffset, int expectedQuantity)
    {
        var apartment = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(70_000m, "PerMotorbike");
        var period = new DateOnly(collection.Year, collection.Month, 1);
        await api.NewVehicle(apartment.Id, "Motorbike", $"29D1{api.Next():00000}",
            period.AddMonths(startOffset).AddDays(startDay - 1).ToString("yyyy-MM-dd"),
            endDay is null ? null : period.AddMonths(endOffset!.Value).AddDays(endDay.Value - 1).ToString("yyyy-MM-dd"));

        var result = await ApiFixture.Post(api.Accountant, "/api/fee-charges/generate",
            new { feeCollectionId = collection.Id, feeCategoryId = category, preview = true });

        var quantity = result.GetProperty("rows").EnumerateArray()
            .Where(r => r.GetProperty("apartmentId").GetInt32() == apartment.Id)
            .Sum(r => r.GetProperty("quantity").GetDecimal());
        Assert.Equal(expectedQuantity, quantity);
    }

    [Fact(DisplayName = "TC-VEH-03 Ngày ngừng gửi trước ngày bắt đầu bị từ chối")]
    public async Task EndBeforeStart()
    {
        var apartment = await api.NewApartment();
        var response = await api.Admin.PostAsJsonAsync("/api/vehicles",
            new { apartmentId = apartment.Id, vehicleType = "Car", licensePlate = $"30E{api.Next():00000}", startDate = "2026-06-02", endDate = "2026-06-01" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
