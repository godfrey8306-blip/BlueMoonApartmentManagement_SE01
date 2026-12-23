namespace BlueMoon.API.Models;

/// <summary>Xe đăng ký gửi. Còn gửi khi chưa có EndDate.</summary>
public class Vehicle
{
    public const string Motorbike = "Motorbike";
    public const string Car = "Car";

    public int Id { get; set; }
    public int ApartmentId { get; set; }
    public int? ResidentId { get; set; }
    public string VehicleType { get; set; } = string.Empty;

    /// <summary>Biển số đã chuẩn hóa: viết hoa, chỉ gồm chữ và số.</summary>
    public string LicensePlate { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }

    /// <summary>Ngày cuối cùng còn gửi.</summary>
    public DateTime? EndDate { get; set; }

    public Apartment? Apartment { get; set; }
    public Resident? Resident { get; set; }
}
