using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using BlueMoon.API.Services.Events;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Đợt quyên góp tự nguyện và các lần đóng góp (US-007 / PBI-008).</summary>
public sealed class DonationService(AppDbContext context, DomainEventPublisher events)
{
    public Task<List<DonationCampaignDto>> ListAsync() =>
        Project(context.DonationCampaigns.AsNoTracking()).OrderByDescending(c => c.StartDate).ThenByDescending(c => c.Id).ToListAsync();

    public async Task<DonationCampaignDto> GetAsync(int id) =>
        await Project(context.DonationCampaigns.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Không tìm thấy đợt quyên góp.");

    public async Task<List<DonationDto>> DonationsAsync(int campaignId)
    {
        await GetAsync(campaignId);
        return await context.Donations.AsNoTracking()
            .Where(d => d.CampaignId == campaignId)
            .OrderByDescending(d => d.DonatedOn).ThenByDescending(d => d.Id)
            .Select(d => new DonationDto
            {
                Id = d.Id,
                ApartmentId = d.ApartmentId,
                ApartmentCode = d.Apartment!.ApartmentCode,
                HeadOfHousehold = d.Apartment.Households.Where(h => h.IsActive)
                    .SelectMany(h => h.Residents).Where(r => r.IsHouseholdHead).Select(r => r.FullName).FirstOrDefault(),
                Amount = d.Amount,
                DonatedOn = d.DonatedOn,
                PaymentMethod = d.PaymentMethod,
                Note = d.Note,
                ReceivedBy = context.Users.Where(u => u.Id == d.ReceivedByUserId).Select(u => u.FullName).FirstOrDefault() ?? string.Empty
            })
            .ToListAsync();
    }

    public async Task<DonationCampaignDto> CreateAsync(DonationCampaignInputDto dto)
    {
        var campaign = new DonationCampaign();
        await ApplyAsync(campaign, dto);
        context.DonationCampaigns.Add(campaign);
        await context.SaveChangesAsync();
        return await GetAsync(campaign.Id);
    }

    public async Task UpdateAsync(int id, DonationCampaignInputDto dto)
    {
        var campaign = await FindAsync(id);
        await ApplyAsync(campaign, dto);
        if (await context.Donations.AnyAsync(d => d.CampaignId == id && (d.DonatedOn < campaign.StartDate || d.DonatedOn > campaign.EndDate)))
            throw BusinessException.Conflict("Đã có đóng góp nằm ngoài khoảng thời gian mới.");
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var campaign = await FindAsync(id);
        if (await context.Donations.AnyAsync(d => d.CampaignId == id))
            throw BusinessException.Conflict("Không thể xóa đợt quyên góp đã có người đóng. Hãy kết thúc đợt.");
        context.DonationCampaigns.Remove(campaign);
        await context.SaveChangesAsync();
    }

    public async Task DonateAsync(int campaignId, DonationInputDto dto, Actor actor)
    {
        var campaign = await FindAsync(campaignId);
        var day = VnClock.AsDate(dto.DonatedOn!.Value);
        if (campaign.IsClosed)
            throw BusinessException.Conflict("Đợt quyên góp đã kết thúc.");
        if (day > VnClock.Today)
            throw BusinessException.Invalid("Ngày đóng góp không được ở tương lai.");
        if (day < campaign.StartDate || day > campaign.EndDate)
            throw BusinessException.Invalid($"Ngày đóng góp phải trong khoảng {campaign.StartDate:dd/MM/yyyy} – {campaign.EndDate:dd/MM/yyyy}.");
        if (!await context.Apartments.AnyAsync(a => a.Id == dto.ApartmentId))
            throw BusinessException.NotFound("Không tìm thấy căn hộ.");

        var donation = new Donation
        {
            CampaignId = campaignId,
            ApartmentId = dto.ApartmentId,
            Amount = Money.Round(dto.Amount),
            DonatedOn = day,
            PaymentMethod = dto.PaymentMethod.Trim(),
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
            ReceivedByUserId = actor.Id
        };
        context.Donations.Add(donation);
        await events.PublishAsync(new DonationReceived(campaign, donation, actor));
        await context.SaveChangesAsync();
    }

    private async Task<DonationCampaign> FindAsync(int id) =>
        await context.DonationCampaigns.FirstOrDefaultAsync(c => c.Id == id)
        ?? throw BusinessException.NotFound("Không tìm thấy đợt quyên góp.");

    private async Task ApplyAsync(DonationCampaign campaign, DonationCampaignInputDto dto)
    {
        if (!await context.FeeCategories.AnyAsync(c => c.Id == dto.FeeCategoryId && !c.IsMandatory))
            throw BusinessException.Invalid("Quỹ nhận đóng góp phải là khoản thu tự nguyện trong danh mục.");
        campaign.FeeCategoryId = dto.FeeCategoryId;
        campaign.Name = dto.Name.Trim();
        campaign.Purpose = dto.Purpose.Trim();
        campaign.StartDate = VnClock.AsDate(dto.StartDate!.Value);
        campaign.EndDate = VnClock.AsDate(dto.EndDate!.Value);
        campaign.IsClosed = dto.IsClosed;
        if (campaign.EndDate < campaign.StartDate)
            throw BusinessException.Invalid("Ngày kết thúc không được trước ngày bắt đầu.");
    }

    private static IQueryable<DonationCampaignDto> Project(IQueryable<DonationCampaign> query) =>
        query.Select(c => new DonationCampaignDto
        {
            Id = c.Id,
            FeeCategoryId = c.FeeCategoryId,
            FundName = c.FeeCategory!.Name,
            Name = c.Name,
            Purpose = c.Purpose,
            StartDate = c.StartDate,
            EndDate = c.EndDate,
            IsClosed = c.IsClosed,
            TotalAmount = c.Donations.Sum(d => (decimal?)d.Amount) ?? 0m,
            DonationCount = c.Donations.Count,
            ApartmentCount = c.Donations.Select(d => d.ApartmentId).Distinct().Count()
        });
}
