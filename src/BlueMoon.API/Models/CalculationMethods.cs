namespace BlueMoon.API.Models;

public static class CalculationMethods
{
    public const string Fixed = "Fixed";
    public const string PerArea = "PerArea";
    public const string PerResident = "PerResident";
    public const string PerMotorbike = "PerMotorbike";
    public const string PerCar = "PerCar";

    /// <summary>Thu hộ: số tiền do nhà cung cấp thông báo, nhập qua danh sách hóa đơn.</summary>
    public const string ProviderBill = "ProviderBill";

    /// <summary>Đóng góp tự nguyện: không bao giờ thành khoản phải thu.</summary>
    public const string Voluntary = "Voluntary";

    public const string Pattern = "^(Fixed|PerArea|PerResident|PerMotorbike|PerCar|ProviderBill|Voluntary)$";
}
