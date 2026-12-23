using BlueMoon.API.Infrastructure;

namespace BlueMoon.API.Models;

/// <summary>Khoản phải thu của một căn hộ trong một đợt thu. Entity tự giữ đúng số tiền và trạng thái của mình.</summary>
public class FeeCharge
{
    public int Id { get; set; }
    public int FeeCollectionId { get; set; }
    public int ApartmentId { get; set; }
    public int FeeCategoryId { get; set; }
    public decimal Quantity { get; set; }

    /// <summary>Đơn giá tại thời điểm lập; không đổi khi danh mục đổi giá.</summary>
    public decimal UnitPrice { get; set; }
    public decimal Amount { get; set; }
    public decimal PaidAmount { get; set; }
    public DateTime? DueDate { get; set; }
    public string Status { get; set; } = "Unpaid";

    public FeeCollection? FeeCollection { get; set; }
    public Apartment? Apartment { get; set; }
    public FeeCategory? FeeCategory { get; set; }
    public ICollection<PaymentDetail> PaymentDetails { get; set; } = new List<PaymentDetail>();

    public static FeeCharge Create(int collectionId, int apartmentId, int categoryId, decimal quantity, decimal unitPrice, DateTime dueDate) => new()
    {
        FeeCollectionId = collectionId,
        ApartmentId = apartmentId,
        FeeCategoryId = categoryId,
        Quantity = quantity,
        UnitPrice = unitPrice,
        Amount = Money.Round(quantity * unitPrice),
        DueDate = dueDate
    };

    /// <summary>Ghi nhận tiền thu. Chỉ gọi khi dòng đã được khóa (FeeChargeService.LockAsync).</summary>
    public void ReceivePayment(decimal amount)
    {
        if (amount > Money.Round(Amount - PaidAmount))
            throw BusinessException.Conflict($"Payment amount for fee charge {Id} exceeds its outstanding amount.");
        PaidAmount = Money.Round(PaidAmount + amount);
        RefreshStatus();
    }

    public void ChangeQuantity(decimal quantity)
    {
        var amount = Money.Round(quantity * UnitPrice);
        if (amount < PaidAmount)
            throw BusinessException.Conflict("Total amount cannot be less than the amount already paid.");
        Quantity = quantity;
        Amount = amount;
        RefreshStatus();
    }

    private void RefreshStatus() =>
        Status = PaidAmount <= 0m ? "Unpaid" : PaidAmount < Amount ? "PartiallyPaid" : "Paid";
}
