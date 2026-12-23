namespace BlueMoon.API.DTOs;

public sealed class PortalSummaryDto
{
    public int HouseholdId { get; init; }
    public string HouseholdCode { get; init; } = string.Empty;
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public decimal OutstandingAmount { get; init; }
    public decimal OverdueAmount { get; init; }
    public int OverdueChargeCount { get; init; }
    public int UnpaidChargeCount { get; init; }
    public DateTime? NextDueDate { get; init; }
    public decimal NextDueAmount { get; init; }
    public decimal PaidThisYear { get; init; }
    public int UnreadNotificationCount { get; init; }
}

public sealed class PortalHouseholdDto
{
    public int Id { get; init; }
    public string HouseholdCode { get; init; } = string.Empty;
    public string ApartmentCode { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public int Floor { get; init; }
    public decimal Area { get; init; }
    public DateTime CreatedAt { get; init; }
    public IReadOnlyCollection<PortalMemberDto> Members { get; init; } = [];
}

public sealed class PortalMemberDto
{
    public int Id { get; init; }
    public string FullName { get; init; } = string.Empty;
    public DateTime? DateOfBirth { get; init; }
    public string Gender { get; init; } = string.Empty;
    public string Relationship { get; init; } = string.Empty;
    public bool IsHouseholdHead { get; init; }
    public string Status { get; init; } = string.Empty;
}
