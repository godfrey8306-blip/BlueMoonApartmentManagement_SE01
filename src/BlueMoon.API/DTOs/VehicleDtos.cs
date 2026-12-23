using System.ComponentModel.DataAnnotations;

namespace BlueMoon.API.DTOs;

public sealed class VehicleInputDto
{
    [Range(1, int.MaxValue)]
    public int ApartmentId { get; set; }

    /// <summary>Chủ xe (không bắt buộc), phải thuộc căn hộ.</summary>
    public int? ResidentId { get; set; }

    [Required, RegularExpression("^(Motorbike|Car)$", ErrorMessage = "Loại xe phải là Motorbike hoặc Car.")]
    public string VehicleType { get; set; } = string.Empty;

    [Required, StringLength(20, MinimumLength = 1)]
    public string LicensePlate { get; set; } = string.Empty;

    [Required]
    public DateTime? StartDate { get; set; }

    /// <summary>Ngày cuối cùng còn gửi; bỏ trống nếu đang gửi.</summary>
    public DateTime? EndDate { get; set; }
}

public sealed class VehicleFilter
{
    /// <summary>Biển số hoặc mã căn hộ.</summary>
    public string? Q { get; set; }
    public string? VehicleType { get; set; }
    public string? Building { get; set; }
    public int? ApartmentId { get; set; }

    /// <summary>true: đang gửi; false: đã ngừng.</summary>
    public bool? Active { get; set; }
}

public sealed class VehicleResponseDto
{
    public int Id { get; init; }
    public int ApartmentId { get; init; }
    public string ApartmentCode { get; init; } = string.Empty;
    public string Building { get; init; } = string.Empty;
    public int? ResidentId { get; init; }
    public string? ResidentFullName { get; init; }
    public string VehicleType { get; init; } = string.Empty;
    public string LicensePlate { get; init; } = string.Empty;
    public DateTime StartDate { get; init; }
    public DateTime? EndDate { get; init; }
}
