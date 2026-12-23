namespace BlueMoon.API.DTOs;

public sealed class RevenueBucketDto
{
    /// <summary>VD: "2026-11", "2026-Q4", "2026".</summary>
    public string Period { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public int PaymentCount { get; init; }
    public IReadOnlyCollection<RevenueByCategoryDto> Categories { get; init; } = [];
}

public sealed class RevenueByCategoryDto
{
    public int FeeCategoryId { get; init; }
    public string FeeCategoryName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}

public sealed class RevenueReportDto
{
    public string GroupBy { get; init; } = "month";
    public DateTime From { get; init; }
    public DateTime To { get; init; }
    public decimal TotalAmount { get; init; }
    public int PaymentCount { get; init; }
    public IReadOnlyCollection<RevenueBucketDto> Buckets { get; init; } = [];
}

public sealed class AgingBucketDto
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public int ChargeCount { get; init; }
    public int ApartmentCount { get; init; }
    public decimal Amount { get; init; }
}

public sealed class OverdueApartmentDto
{
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public string? HouseholdCode { get; init; }
    public string? HeadOfHousehold { get; init; }
    public string? PhoneNumber { get; init; }
    public int ChargeCount { get; init; }
    public decimal OverdueAmount { get; init; }
    public int MaxDaysOverdue { get; init; }
    public DateTime? LastReminderAt { get; init; }
}

public sealed class AgingReportDto
{
    public decimal TotalOutstanding { get; init; }
    public decimal OverdueAmount { get; init; }
    public int OverdueApartmentCount { get; init; }
    public IReadOnlyCollection<AgingBucketDto> Buckets { get; init; } = [];
    public IReadOnlyCollection<OverdueApartmentDto> Apartments { get; init; } = [];
}
