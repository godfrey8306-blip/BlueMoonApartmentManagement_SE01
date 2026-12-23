using BlueMoon.API.Infrastructure;

namespace BlueMoon.API.Services.Events;

public sealed class PaymentReceiptForResident(NotificationService notifications) : IDomainEventHandler<PaymentRecorded>
{
    public Task HandleAsync(PaymentRecorded e)
    {
        var items = string.Join(", ", e.Charges.Select(c => $"{c.FeeCategory!.Name} {c.FeeCollection!.Month:00}/{c.FeeCollection.Year}"));
        return notifications.NotifyApartmentAsync(e.Apartment.Id, e.Actor.Id, "PaymentReceived",
            $"Đã nhận thanh toán {e.Payment.TotalAmount:N0} đ",
            $"Phiếu thu {e.Payment.ReceiptNumber} ngày {VnClock.DateOf(e.Payment.PaymentDate):dd/MM/yyyy}: {items}. Cảm ơn quý cư dân!",
            "/portal/payments", "success");
    }
}

public sealed class PaymentAlertForStaff(NotificationService notifications) : IDomainEventHandler<PaymentRecorded>
{
    public Task HandleAsync(PaymentRecorded e)
    {
        var day = VnClock.DateOf(e.Payment.PaymentDate);
        var late = e.Charges.Count(c => c.DueDate.HasValue && day > VnClock.AsDate(c.DueDate.Value));
        return notifications.NotifyStaffAsync(e.Actor.Id, "Payment",
            $"Phiếu thu {e.Payment.ReceiptNumber} — căn {e.Apartment.ApartmentCode}",
            $"{e.Actor.Name} đã thu {e.Payment.TotalAmount:N0} đ ({e.Payment.PaymentMethod})" +
            (late > 0 ? $", trong đó {late} khoản nộp trễ hạn." : "."),
            $"/payments?q={Uri.EscapeDataString(e.Payment.ReceiptNumber)}", late > 0 ? "warning" : "success");
    }
}

public sealed class ChargesGeneratedAlert(NotificationService notifications) : IDomainEventHandler<ChargesGenerated>
{
    public Task HandleAsync(ChargesGenerated e) =>
        notifications.NotifyStaffAsync(e.Actor.Id, "FeeCharges",
            $"Đã lập danh sách phải thu: {e.Category.Name}",
            $"{e.Actor.Name} đã sinh {e.Count} khoản \"{e.Category.Name}\" cho {e.Collection.Name}, tổng {e.TotalAmount:N0} đ, hạn {e.DueDate:dd/MM/yyyy}.",
            $"/fee-charges?feeCollectionId={e.Collection.Id}&feeCategoryId={e.Category.Id}");
}

public sealed class FeePriceChangedAlert(NotificationService notifications) : IDomainEventHandler<FeePriceChanged>
{
    public Task HandleAsync(FeePriceChanged e) =>
        notifications.NotifyStaffAsync(e.Actor.Id, "FeeCategory",
            $"Đổi đơn giá: {e.Category.Name}",
            $"{e.Actor.Name} đã đổi đơn giá \"{e.Category.Name}\" từ {e.OldPrice:N0} đ thành {e.NewPrice.UnitPrice:N0} đ/{e.Category.Unit}, " +
            $"áp dụng cho kỳ thu bắt đầu từ {e.NewPrice.EffectiveFrom:dd/MM/yyyy}. Khoản đã lập không đổi.",
            "/fee-categories", "warning");
}

public sealed class DonationThanksForResident(NotificationService notifications) : IDomainEventHandler<DonationReceived>
{
    public Task HandleAsync(DonationReceived e) =>
        notifications.NotifyApartmentAsync(e.Donation.ApartmentId, e.Actor.Id, "Donation",
            $"Cảm ơn quý cư dân đã đóng góp {e.Donation.Amount:N0} đ",
            $"Ban quản trị đã nhận đóng góp cho \"{e.Campaign.Name}\" ngày {e.Donation.DonatedOn:dd/MM/yyyy}.",
            null, "success");
}
