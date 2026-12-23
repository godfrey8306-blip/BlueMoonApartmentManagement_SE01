namespace BlueMoon.API.Models;

/// <summary>Đợt quyên góp tự nguyện (US-007 / PBI-008). Tách khỏi đợt thu phí nên không sinh công nợ.</summary>
public class DonationCampaign
{
    public int Id { get; set; }

    /// <summary>Quỹ nhận tiền: một khoản thu tự nguyện trong danh mục.</summary>
    public int FeeCategoryId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsClosed { get; set; }

    public FeeCategory? FeeCategory { get; set; }
    public ICollection<Donation> Donations { get; set; } = new List<Donation>();
}

/// <summary>Một lần đóng góp của một căn hộ, số tiền tùy tâm.</summary>
public class Donation
{
    public int Id { get; set; }
    public int CampaignId { get; set; }
    public int ApartmentId { get; set; }
    public decimal Amount { get; set; }

    /// <summary>Ngày đóng góp (00:00 UTC theo lịch VN).</summary>
    public DateTime DonatedOn { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string? Note { get; set; }
    public int ReceivedByUserId { get; set; }

    public DonationCampaign? Campaign { get; set; }
    public Apartment? Apartment { get; set; }
}
