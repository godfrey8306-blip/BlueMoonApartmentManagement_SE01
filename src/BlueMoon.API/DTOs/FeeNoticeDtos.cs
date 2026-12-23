using BlueMoon.API.Infrastructure;

namespace BlueMoon.API.DTOs;

public sealed class IssueNoticesRequestDto
{
    public string? Message { get; set; }

    /// <summary>true → phát hành lại cả cho căn đã có giấy báo.</summary>
    public bool Reissue { get; set; }
}

public sealed class FeeNoticeDto
{
    public int Id { get; init; }
    public string Type { get; init; } = "Notice";
    public int FeeCollectionId { get; init; }
    public string FeeCollectionName { get; init; } = string.Empty;
    public int Month { get; init; }
    public int Year { get; init; }
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public string? HouseholdCode { get; init; }
    public string? HeadOfHousehold { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal OutstandingAmount { get; init; }
    public DateTime DueDate { get; init; }
    public string? Message { get; init; }
    public DateTime IssuedAt { get; init; }
    public string IssuedByUsername { get; init; } = string.Empty;
    public IReadOnlyCollection<FeeNoticeLineDto> Lines { get; init; } = [];
    public bool IsOverdue => VnClock.IsOverdue(DueDate, OutstandingAmount);
}

public sealed class FeeNoticeLineDto
{
    public string FeeCategoryName { get; init; } = string.Empty;
    public string Unit { get; init; } = string.Empty;
    public decimal Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal Amount { get; init; }
    public decimal PaidAmount { get; init; }
}

public sealed class IssueResultDto
{
    public int NoticeCount { get; init; }
    public int SkippedCount { get; init; }
    public int NotifiedAccountCount { get; init; }
    public decimal TotalAmount { get; init; }
}
