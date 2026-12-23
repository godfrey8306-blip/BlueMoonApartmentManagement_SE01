using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;

namespace BlueMoon.API.Services.Fees;

/// <summary>Số liệu của một căn hộ trong kỳ thu, đủ để mọi cách tính dùng.</summary>
public sealed record BillingContext(decimal Area, int Residents, int Motorbikes, int Cars);

/// <summary>
/// Strategy: mỗi cách tính phí là một lớp, trả về số lượng để nhân với đơn giá.
/// Thêm cách tính mới = thêm một lớp và đăng ký trong Program.cs, không sửa FeeChargeService.
/// </summary>
public interface IFeeCalculator
{
    string Method { get; }
    decimal QuantityFor(BillingContext apartment);
}

public sealed class FixedFeeCalculator : IFeeCalculator
{
    public string Method => CalculationMethods.Fixed;
    public decimal QuantityFor(BillingContext apartment) => 1m;
}

public sealed class AreaFeeCalculator : IFeeCalculator
{
    public string Method => CalculationMethods.PerArea;
    public decimal QuantityFor(BillingContext apartment) => apartment.Area;
}

public sealed class ResidentFeeCalculator : IFeeCalculator
{
    public string Method => CalculationMethods.PerResident;
    public decimal QuantityFor(BillingContext apartment) => apartment.Residents;
}

public sealed class MotorbikeFeeCalculator : IFeeCalculator
{
    public string Method => CalculationMethods.PerMotorbike;
    public decimal QuantityFor(BillingContext apartment) => apartment.Motorbikes;
}

public sealed class CarFeeCalculator : IFeeCalculator
{
    public string Method => CalculationMethods.PerCar;
    public decimal QuantityFor(BillingContext apartment) => apartment.Cars;
}

/// <summary>Chọn strategy theo CalculationMethod của khoản thu.</summary>
public sealed class FeeCalculatorSelector(IEnumerable<IFeeCalculator> calculators)
{
    private readonly Dictionary<string, IFeeCalculator> _byMethod = calculators.ToDictionary(c => c.Method);

    public IFeeCalculator For(FeeCategory category) =>
        _byMethod.TryGetValue(category.CalculationMethod, out var calculator)
            ? calculator
            : throw BusinessException.Conflict(category.CalculationMethod == CalculationMethods.ProviderBill
                ? $"\"{category.Name}\" là khoản thu hộ: hãy nhập danh sách hóa đơn từ nhà cung cấp."
                : $"Khoản thu \"{category.Name}\" không có cách tính tự động.");
}
