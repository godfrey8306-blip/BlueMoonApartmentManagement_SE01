using System.ComponentModel.DataAnnotations;
using BlueMoon.API.Models;

namespace BlueMoon.API.DTOs;

public class FeeCategoryCreateDto
{
    [Required]
    [RegularExpression("^[A-Za-z0-9_-]{2,20}$", ErrorMessage = "Mã khoản thu gồm 2–20 chữ không dấu, số, gạch ngang hoặc gạch dưới.")]
    public string Code { get; set; } = string.Empty;

    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    [StringLength(50, MinimumLength = 1)]
    public string Unit { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "1000000000000", ParseLimitsInInvariantCulture = true)]
    public decimal UnitPrice { get; set; }

    /// <summary>Đơn giá áp dụng cho các kỳ thu bắt đầu từ ngày này. Bỏ trống → ngày 1 của tháng hiện tại.</summary>
    public DateTime? EffectiveFrom { get; set; }

    [Required]
    [RegularExpression(CalculationMethods.Pattern, ErrorMessage = "Cách tính không hợp lệ.")]
    public string CalculationMethod { get; set; } = string.Empty;

    public bool IsMandatory { get; set; }
}

public sealed class FeeCategoryUpdateDto : FeeCategoryCreateDto
{
    public bool IsActive { get; set; } = true;
}

public sealed class FeeCategoryResponseDto
{
    public int Id { get; init; }
    public string Code { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Unit { get; init; } = string.Empty;

    /// <summary>Đơn giá đang có hiệu lực hôm nay (chưa có thì là giá sắp áp dụng gần nhất).</summary>
    public decimal UnitPrice { get; init; }

    /// <summary>Lịch sử giá, mới nhất trước; gồm cả giá đã hẹn cho tương lai.</summary>
    public IReadOnlyCollection<FeePriceDto> Prices { get; init; } = [];
    public string CalculationMethod { get; init; } = string.Empty;
    public bool IsMandatory { get; init; }
    public bool IsActive { get; init; }
}

public sealed class FeePriceDto
{
    public decimal UnitPrice { get; init; }
    public DateTime EffectiveFrom { get; init; }
    public DateTime CreatedAt { get; init; }
    public string? CreatedBy { get; init; }
}
