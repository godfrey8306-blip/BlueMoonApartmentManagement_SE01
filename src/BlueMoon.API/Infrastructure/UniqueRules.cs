namespace BlueMoon.API.Infrastructure;

/// <summary>
/// Quy tắc "chỉ được có một" do unique index giữ. Code vẫn kiểm tra trước để báo lỗi sớm,
/// nhưng chỉ index mới chặn được khi nhiều người ghi cùng lúc (BUG-04).
/// </summary>
public static class UniqueRules
{
    public const string ActiveHousehold = "IX_Households_OneActivePerApartment";
    public const string HouseholdHead = "IX_Residents_OneHeadPerHousehold";
    public const string CollectionPeriod = "IX_FeeCollections_Month_Year";

    /// <summary>Tên ràng buộc → thông báo cho người dùng.</summary>
    public static readonly IReadOnlyDictionary<string, string> Messages = new Dictionary<string, string>
    {
        [ActiveHousehold] = "Căn hộ này đang có hộ gia đình khác sinh sống.",
        [HouseholdHead] = "Hộ gia đình này đã có chủ hộ. Bỏ chọn chủ hộ cũ trước.",
        [CollectionPeriod] = "Đã tồn tại đợt thu cho tháng/năm này.",
        ["IX_Households_HouseholdCode"] = "Mã hộ gia đình đã tồn tại.",
        ["IX_Residents_IdentityNumber"] = "Số CCCD/CMND đã tồn tại."
    };
}
