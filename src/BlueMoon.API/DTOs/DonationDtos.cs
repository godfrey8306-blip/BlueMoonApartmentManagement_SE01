using System.ComponentModel.DataAnnotations;

namespace BlueMoon.API.DTOs;

public sealed class DonationCampaignInputDto
{
    [Range(1, int.MaxValue)]
    public int FeeCategoryId { get; set; }

    [Required, StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Required, StringLength(1000, MinimumLength = 1)]
    public string Purpose { get; set; } = string.Empty;

    [Required]
    public DateTime? StartDate { get; set; }

    [Required]
    public DateTime? EndDate { get; set; }

    public bool IsClosed { get; set; }
}

public sealed class DonationInputDto
{
    [Range(1, int.MaxValue)]
    public int ApartmentId { get; set; }

    [Range(typeof(decimal), "1", "1000000000000", ParseLimitsInInvariantCulture = true, ErrorMessage = "Số tiền đóng góp phải từ 1 đồng.")]
    public decimal Amount { get; set; }

    [Required]
    public DateTime? DonatedOn { get; set; }

    [Required, StringLength(50, MinimumLength = 1)]
    public string PaymentMethod { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }
}

public sealed class DonationCampaignDto
{
    public int Id { get; init; }
    public int FeeCategoryId { get; init; }
    public string FundName { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string Purpose { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime EndDate { get; init; }
    public bool IsClosed { get; init; }
    public decimal TotalAmount { get; init; }
    public int DonationCount { get; init; }

    /// <summary>Số căn hộ khác nhau đã đóng góp.</summary>
    public int ApartmentCount { get; init; }
}

public sealed class DonationDto
{
    public int Id { get; init; }
    public string ReceiptNumber => $"DG-{Id:000000}";
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public string? HeadOfHousehold { get; init; }
    public decimal Amount { get; init; }
    public DateTime DonatedOn { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    public string? Note { get; init; }
    public string ReceivedBy { get; init; } = string.Empty;
}
