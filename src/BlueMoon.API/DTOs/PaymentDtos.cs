using System.ComponentModel.DataAnnotations;

namespace BlueMoon.API.DTOs;

public sealed class PaymentCreateDto
{
    [Range(1, int.MaxValue)]
    public int ApartmentId { get; set; }

    [Range(1, int.MaxValue)]
    public int? ResidentId { get; set; }

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string ReceiptNumber { get; set; } = string.Empty;

    public DateTime? PaymentDate { get; set; }

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string PaymentMethod { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Note { get; set; }

    [Required]
    [MinLength(1)]
    public List<PaymentDetailCreateDto> Details { get; set; } = [];
}

public sealed class PaymentDetailCreateDto
{
    [Range(1, int.MaxValue)]
    public int FeeChargeId { get; set; }

    [Range(typeof(decimal), "0.01", "1000000000000", ParseLimitsInInvariantCulture = true)]
    public decimal Amount { get; set; }
}

public sealed class PaymentResponseDto
{
    public int Id { get; init; }
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public int? ResidentId { get; init; }
    public string ResidentFullName { get; init; } = string.Empty;
    public int ReceivedByUserId { get; init; }
    public string ReceivedByUsername { get; init; } = string.Empty;
    public string ReceiptNumber { get; init; } = string.Empty;
    public DateTime PaymentDate { get; init; }
    public decimal TotalAmount { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    public string Note { get; init; } = string.Empty;
    public IReadOnlyCollection<PaymentDetailResponseDto> Details { get; init; } = [];
}

public sealed class PaymentDetailResponseDto
{
    public int Id { get; init; }
    public int FeeChargeId { get; init; }
    public string FeeCategoryName { get; init; } = string.Empty;
    public int FeeCollectionId { get; init; }
    public string FeeCollectionName { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public DateTime? DueDate { get; init; }

    /// <summary>Nộp sau hạn (so theo ngày VN).</summary>
    public bool IsLate { get; init; }
}

/// <summary>Bộ lọc của GET /api/payments. Q: mã phiếu / mã căn / tên người nộp (không dấu).</summary>
public sealed class PaymentFilter
{
    public string? Q { get; set; }
    public int? ApartmentId { get; set; }
    public int? FeeChargeId { get; set; }
    public int? FeeCollectionId { get; set; }
    public string? ReceiptNumber { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Method { get; set; }
    public string? Building { get; set; }
}

public sealed class PaymentDetailHistoryDto
{
    public int PaymentId { get; init; }
    public string ReceiptNumber { get; init; } = string.Empty;
    public DateTime PaymentDate { get; init; }
    public string PaymentMethod { get; init; } = string.Empty;
    public decimal Amount { get; init; }
}
