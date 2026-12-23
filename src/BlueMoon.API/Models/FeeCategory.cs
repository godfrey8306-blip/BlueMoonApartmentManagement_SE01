namespace BlueMoon.API.Models;

public class FeeCategory
{
    public int Id { get; set; }

    /// <summary>Mã khoản thu, duy nhất, viết hoa (vd. PQL, GUIXEMAY).</summary>
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Unit { get; set; } = string.Empty;

    /// <summary>Một trong <see cref="CalculationMethods"/>.</summary>
    public string CalculationMethod { get; set; } = string.Empty;
    public bool IsMandatory { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<FeePrice> Prices { get; set; } = new List<FeePrice>();
    public ICollection<FeeCharge> FeeCharges { get; set; } = new List<FeeCharge>();
}
