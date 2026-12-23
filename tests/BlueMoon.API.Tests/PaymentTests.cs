using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Tests;

[Collection("api")]
public sealed class PaymentTests(ApiFixture api)
{
    [Fact(DisplayName = "TC-PAY-01 Nộp đủ → khoản chuyển sang Paid")]
    public async Task FullPayment()
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 100_000m);

        var response = await api.Pay(apartment.Id, charge, 100_000m);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        await AssertCharge(charge, 100_000m, "Paid");
    }

    [Fact(DisplayName = "TC-PAY-02 Nộp một phần → PartiallyPaid, nộp nốt → Paid")]
    public async Task PartialPayment()
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 100_000m);

        await api.Pay(apartment.Id, charge, 40_000m);
        await AssertCharge(charge, 40_000m, "PartiallyPaid");

        await api.Pay(apartment.Id, charge, 60_000m);
        await AssertCharge(charge, 100_000m, "Paid");
    }

    [Theory(DisplayName = "TC-PAY-03 Số tiền vượt nợ, bằng 0 hoặc âm bị từ chối")]
    [InlineData(100_000.01, HttpStatusCode.Conflict)]
    [InlineData(0, HttpStatusCode.BadRequest)]
    [InlineData(-1, HttpStatusCode.BadRequest)]
    public async Task InvalidAmount(double amount, HttpStatusCode expected)
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 100_000m);

        var response = await api.Pay(apartment.Id, charge, (decimal)amount);

        Assert.Equal(expected, response.StatusCode);
        await AssertCharge(charge, 0m, "Unpaid");
    }

    [Fact(DisplayName = "TC-PAY-04 Không thu khoản của căn hộ khác")]
    public async Task OtherApartment()
    {
        var owner = await api.NewApartment();
        var other = await api.NewApartment();
        var charge = await api.NewCharge(owner.Id, 100_000m);

        var response = await api.Pay(other.Id, charge, 100_000m);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact(DisplayName = "TC-PAY-05 Nhiều người cùng thu một khoản → chỉ một phiếu thành công (BUG-01)")]
    public async Task ConcurrentPayments()
    {
        var apartment = await api.NewApartment();
        var charge = await api.NewCharge(apartment.Id, 100_000m);

        var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => api.Pay(apartment.Id, charge, 100_000m)));

        await using var db = api.NewDbContext();
        var collected = await db.PaymentDetails.Where(d => d.FeeChargeId == charge).SumAsync(d => d.Amount);
        Assert.Equal(100_000m, collected);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(7, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    private async Task AssertCharge(int id, decimal paid, string status)
    {
        await using var db = api.NewDbContext();
        var charge = await db.FeeCharges.SingleAsync(c => c.Id == id);
        Assert.Equal(paid, charge.PaidAmount);
        Assert.Equal(status, charge.Status);
    }
}
