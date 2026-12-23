namespace BlueMoon.API.DTOs;

public sealed class NotificationDto
{
    public int Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Severity { get; init; } = "info";
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? Link { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? ReadAt { get; init; }
    public bool IsRead => ReadAt.HasValue;
}

public sealed class StaffAlertsDto
{
    public int OverdueChargeCount { get; init; }
    public decimal OverdueAmount { get; init; }
    public int OverdueApartmentCount { get; init; }
    public int DueSoonChargeCount { get; init; }
    public decimal DueSoonAmount { get; init; }
    public IReadOnlyCollection<AlertCollectionDto> OpenCollectionsWithoutNotice { get; init; } = [];
    public IReadOnlyCollection<AlertCollectionDto> OpenCollectionsPastDue { get; init; } = [];
}

public sealed class AlertCollectionDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public DateTime DueDate { get; init; }
    public int ChargeCount { get; init; }
    public decimal OutstandingAmount { get; init; }
}
