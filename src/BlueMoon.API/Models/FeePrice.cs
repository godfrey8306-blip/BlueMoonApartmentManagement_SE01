namespace BlueMoon.API.Models;

/// <summary>
/// Đơn giá của khoản thu kể từ một ngày. Chỉ thêm, không sửa/xóa, nên đây cũng là lịch sử đổi giá (PBI-007).
/// Giá của ngày D = dòng có EffectiveFrom ≤ D muộn nhất; trùng ngày thì dòng thêm sau thắng.
/// </summary>
public class FeePrice
{
    public int Id { get; set; }
    public int FeeCategoryId { get; set; }
    public decimal UnitPrice { get; set; }

    /// <summary>Ngày bắt đầu áp dụng (00:00 UTC theo lịch VN).</summary>
    public DateTime EffectiveFrom { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Null với giá có từ trước khi hệ thống lưu lịch sử.</summary>
    public int? CreatedByUserId { get; set; }

    public FeeCategory? FeeCategory { get; set; }
}
