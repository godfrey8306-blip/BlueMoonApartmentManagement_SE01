using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;

namespace BlueMoon.API.Services.Events;

/// <summary>Sự kiện nghiệp vụ đã xảy ra. Service phát ra mà không cần biết ai quan tâm.</summary>
public interface IDomainEvent
{
    Actor Actor { get; }
}

public sealed record PaymentRecorded(Payment Payment, Apartment Apartment, IReadOnlyList<FeeCharge> Charges, Actor Actor) : IDomainEvent;
public sealed record ChargesGenerated(FeeCollection Collection, FeeCategory Category, int Count, decimal TotalAmount, DateTime DueDate, Actor Actor) : IDomainEvent;
public sealed record FeePriceChanged(FeeCategory Category, decimal OldPrice, FeePrice NewPrice, Actor Actor) : IDomainEvent;
public sealed record DonationReceived(DonationCampaign Campaign, Donation Donation, Actor Actor) : IDomainEvent;

/// <summary>Observer: lớp muốn phản ứng với sự kiện TEvent thì cài đặt interface này và đăng ký trong Program.cs.</summary>
public interface IDomainEventHandler<in TEvent> where TEvent : IDomainEvent
{
    Task HandleAsync(TEvent domainEvent);
}

/// <summary>
/// Subject: gọi lần lượt mọi observer của sự kiện. Chạy đồng bộ, trước SaveChanges,
/// nên thông báo được lưu (hoặc hủy) cùng transaction với nghiệp vụ.
/// </summary>
public sealed class DomainEventPublisher(IServiceProvider services)
{
    public async Task PublishAsync<TEvent>(TEvent domainEvent) where TEvent : IDomainEvent
    {
        foreach (var handler in services.GetServices<IDomainEventHandler<TEvent>>())
            await handler.HandleAsync(domainEvent);
    }
}
