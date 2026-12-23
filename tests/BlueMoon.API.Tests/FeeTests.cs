using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Tests;

/// <summary>Danh mục khoản thu, đơn giá theo thời gian, lập danh sách phải thu, thu hộ.</summary>
[Collection("api")]
public sealed class FeeTests(ApiFixture api)
{
    private Task<HttpResponseMessage> Generate(int collectionId, int categoryId, bool preview = false) =>
        api.Accountant.PostAsJsonAsync("/api/fee-charges/generate", new { feeCollectionId = collectionId, feeCategoryId = categoryId, preview });

    private static JsonElement? RowOf(JsonElement result, int apartmentId) =>
        result.GetProperty("rows").EnumerateArray().Where(r => r.GetProperty("apartmentId").GetInt32() == apartmentId)
            .Select(r => (JsonElement?)r).SingleOrDefault();

    [Theory(DisplayName = "TC-FEE-01 Số tiền theo từng cách tính")]
    [InlineData("Fixed", 50_000, 50_000)]
    [InlineData("PerArea", 7_000, 7_000 * 75.5)]
    [InlineData("PerResident", 15_000, 15_000 * 3)]
    [InlineData("PerMotorbike", 70_000, 70_000 * 2)]
    [InlineData("PerCar", 1_200_000, 1_200_000)]
    public async Task AmountPerMethod(string method, double price, double expected)
    {
        var apartment = await api.NewApartment(area: 75.5m, residents: 3);
        var n = api.Next();
        await api.NewVehicle(apartment.Id, "Motorbike", $"29B1{n:00000}", "2026-01-01");
        await api.NewVehicle(apartment.Id, "Motorbike", $"29C1{n:00000}", "2026-01-01");
        await api.NewVehicle(apartment.Id, "Car", $"30A{n:00000}", "2026-01-01");
        var collection = await api.NewCollection();
        var category = await api.NewCategory((decimal)price, method);

        var result = await ApiFixture.Json(await Generate(collection.Id, category));

        Assert.Equal((decimal)expected, RowOf(result, apartment.Id)!.Value.GetProperty("amount").GetDecimal());
    }

    [Fact(DisplayName = "TC-FEE-02 Lập lại cùng đợt + khoản thu không tạo trùng")]
    public async Task GenerateTwice()
    {
        var apartment = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(10_000m);

        await ApiFixture.Json(await Generate(collection.Id, category));
        var second = await ApiFixture.Json(await Generate(collection.Id, category));

        Assert.Equal(0, second.GetProperty("createdCount").GetInt32());
        await using var db = api.NewDbContext();
        Assert.Equal(1, await db.FeeCharges.CountAsync(c => c.ApartmentId == apartment.Id && c.FeeCategoryId == category));
    }

    [Fact(DisplayName = "TC-FEE-03 Xem trước không ghi dữ liệu")]
    public async Task PreviewDoesNotWrite()
    {
        await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(10_000m);

        await ApiFixture.Json(await Generate(collection.Id, category, preview: true));

        await using var db = api.NewDbContext();
        Assert.False(await db.FeeCharges.AnyAsync(c => c.FeeCategoryId == category));
    }

    [Fact(DisplayName = "TC-FEE-04 Đổi giá: kỳ cũ giữ giá cũ, kỳ sau dùng giá mới, có lịch sử")]
    public async Task PriceByPeriod()
    {
        var apartment = await api.NewApartment();
        var before = await api.NewCollection();
        var after = await api.NewCollection();
        var category = await api.NewCategory(10_000m);
        var current = await ApiFixture.Json(await api.Accountant.GetAsync($"/api/feecategories/{category}"));

        await ApiFixture.Json(await Generate(before.Id, category));
        var update = await api.Accountant.PutAsJsonAsync($"/api/feecategories/{category}", new
        {
            code = current.GetProperty("code").GetString(),
            name = current.GetProperty("name").GetString(),
            unit = "đơn vị",
            unitPrice = 12_000,
            effectiveFrom = $"{after.Year}-{after.Month:00}-01",
            calculationMethod = "Fixed",
            isMandatory = true,
            isActive = true
        });
        Assert.Equal(HttpStatusCode.NoContent, update.StatusCode);
        var result = await ApiFixture.Json(await Generate(after.Id, category));

        Assert.Equal(12_000m, RowOf(result, apartment.Id)!.Value.GetProperty("amount").GetDecimal());
        await using var db = api.NewDbContext();
        Assert.Equal(10_000m, (await db.FeeCharges.SingleAsync(c => c.ApartmentId == apartment.Id && c.FeeCollectionId == before.Id && c.FeeCategoryId == category)).Amount);
        var history = await ApiFixture.Json(await api.Accountant.GetAsync($"/api/feecategories/{category}"));
        Assert.Equal(2, history.GetProperty("prices").GetArrayLength());
        Assert.Equal(10_000m, history.GetProperty("unitPrice").GetDecimal()); // giá mới hẹn cho tương lai, hôm nay vẫn giá cũ
    }

    [Fact(DisplayName = "TC-FEE-05 Mã khoản thu trùng (không phân biệt hoa thường) bị từ chối")]
    public async Task DuplicateCode()
    {
        var code = $"dup{api.Next()}";
        object Body(string c) => new { code = c, name = $"Khoản {api.Next()}", unit = "x", unitPrice = 1, calculationMethod = "Fixed", isMandatory = true };
        await ApiFixture.PostId(api.Accountant, "/api/feecategories", Body(code));

        var response = await api.Accountant.PostAsJsonAsync("/api/feecategories", Body(code.ToUpperInvariant()));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact(DisplayName = "TC-FEE-06 Đơn giá âm bị từ chối")]
    public async Task NegativePrice()
    {
        var response = await api.Accountant.PostAsJsonAsync("/api/feecategories",
            new { code = $"NEG{api.Next()}", name = $"Khoản {api.Next()}", unit = "x", unitPrice = -1, calculationMethod = "Fixed", isMandatory = true });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "TC-FEE-07 Đợt thu đã đóng không lập thêm khoản")]
    public async Task ClosedCollection()
    {
        var collection = await api.NewCollection();
        var category = await api.NewCategory(10_000m);
        await api.Accountant.PatchAsJsonAsync($"/api/feecollections/{collection.Id}/status", new { status = "Closed" });

        Assert.Equal(HttpStatusCode.Conflict, (await Generate(collection.Id, category)).StatusCode);
    }

    [Fact(DisplayName = "TC-FEE-08 Đợt thu đã hủy không còn trong danh sách nợ (BUG-03)")]
    public async Task CancelledIsNotDebt()
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 10_000m);
        await using var db = api.NewDbContext();
        var collectionId = (await db.FeeCharges.SingleAsync(c => c.Id == charge)).FeeCollectionId;
        var url = $"/api/fee-charges?outstanding=true&apartmentId={apartment.Id}";
        Assert.Equal(1, (await ApiFixture.Json(await api.Accountant.GetAsync(url))).GetArrayLength());

        await api.Accountant.PatchAsJsonAsync($"/api/feecollections/{collectionId}/status", new { status = "Cancelled" });

        Assert.Equal(0, (await ApiFixture.Json(await api.Accountant.GetAsync(url))).GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await api.Pay(apartment.Id, charge, 10_000m)).StatusCode);
    }

    [Fact(DisplayName = "TC-FEE-09 Không hủy được đợt thu đã có thanh toán")]
    public async Task CannotCancelPaidCollection()
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 10_000m);
        await api.Pay(apartment.Id, charge, 1_000m);
        await using var db = api.NewDbContext();
        var collectionId = (await db.FeeCharges.SingleAsync(c => c.Id == charge)).FeeCollectionId;

        var response = await api.Accountant.PatchAsJsonAsync($"/api/feecollections/{collectionId}/status", new { status = "Cancelled" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact(DisplayName = "TC-FEE-10 Đổi hạn nộp của đợt kéo theo khoản dùng hạn chung (BUG-02)")]
    public async Task DueDateFollowsCollection()
    {
        var apartment = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(10_000m);
        await ApiFixture.Json(await Generate(collection.Id, category));

        var response = await api.Accountant.PutAsJsonAsync($"/api/feecollections/{collection.Id}",
            new { name = "Đổi hạn", month = collection.Month, year = collection.Year, status = "Open", dueDate = $"{collection.Year}-{collection.Month:00}-15" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        await using var db = api.NewDbContext();
        var expected = new DateTime(collection.Year, collection.Month, 15, 0, 0, 0, DateTimeKind.Utc);
        Assert.Equal(expected, (await db.FeeCollections.SingleAsync(c => c.Id == collection.Id)).DueDate);
        Assert.Equal(expected, (await db.FeeCharges.SingleAsync(c => c.ApartmentId == apartment.Id && c.FeeCategoryId == category)).DueDate);
    }

    // ── Thu hộ điện, nước, internet ─────────────────────────

    private Task<HttpResponseMessage> Import(int collectionId, int categoryId, bool preview, params (string Code, decimal Amount)[] rows) =>
        api.Accountant.PostAsJsonAsync("/api/fee-charges/provider-bills", new
        {
            feeCollectionId = collectionId, feeCategoryId = categoryId, preview,
            rows = rows.Select(r => new { apartmentCode = r.Code, amount = r.Amount })
        });

    [Fact(DisplayName = "TC-BILL-01 Nhập hóa đơn hợp lệ → mỗi căn một khoản đúng số tiền")]
    public async Task ImportBills()
    {
        var first = await api.NewApartment();
        var second = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(0m, "ProviderBill");

        await ApiFixture.Json(await Import(collection.Id, category, false, (first.ApartmentCode.ToLowerInvariant(), 512_300m), (second.ApartmentCode, 87_000m)));

        await using var db = api.NewDbContext();
        var amounts = await db.FeeCharges.Where(c => c.FeeCategoryId == category).ToDictionaryAsync(c => c.ApartmentId, c => c.Amount);
        Assert.Equal(512_300m, amounts[first.Id]);
        Assert.Equal(87_000m, amounts[second.Id]);
    }

    [Fact(DisplayName = "TC-BILL-02 Còn dòng lỗi → báo đúng dòng và không ghi khoản nào")]
    public async Task ImportRejectsBadRows()
    {
        var good = await api.NewApartment();
        var zero = await api.NewApartment();
        var collection = await api.NewCollection();
        var category = await api.NewCategory(0m, "ProviderBill");
        (string, decimal)[] rows = [(good.ApartmentCode, 1_000m), (good.ApartmentCode, 2_000m), ("KHONG-CO", 1_000m), (zero.ApartmentCode, 0m)];

        var preview = await ApiFixture.Json(await Import(collection.Id, category, true, rows));
        var commit = await Import(collection.Id, category, false, rows);

        Assert.Equal([2, 3, 4], preview.GetProperty("rows").EnumerateArray()
            .Where(r => r.GetProperty("error").ValueKind == JsonValueKind.String).Select(r => r.GetProperty("line").GetInt32()));
        Assert.Equal(HttpStatusCode.BadRequest, commit.StatusCode);
        await using var db = api.NewDbContext();
        Assert.False(await db.FeeCharges.AnyAsync(c => c.FeeCategoryId == category));
    }

    [Fact(DisplayName = "TC-BILL-03 Khoản thu hộ không lập tự động theo đơn giá")]
    public async Task ProviderBillCannotGenerate()
    {
        var collection = await api.NewCollection();
        var category = await api.NewCategory(0m, "ProviderBill");
        Assert.Equal(HttpStatusCode.Conflict, (await Generate(collection.Id, category)).StatusCode);
    }
}
