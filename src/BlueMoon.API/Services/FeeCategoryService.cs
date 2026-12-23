using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using BlueMoon.API.Services.Events;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Danh mục khoản thu (PBI-006 → PBI-010).</summary>
public sealed class FeeCategoryService(AppDbContext context, NotificationService notifications, DomainEventPublisher events)
{
    public Task<List<FeeCategoryResponseDto>> ListAsync(bool? isActive, string? name)
    {
        var query = context.FeeCategories.AsNoTracking();
        if (isActive.HasValue)
            query = query.Where(f => f.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(name))
        {
            var pattern = TextNormalizer.LikePattern(name.Trim());
            query = query.Where(f => EF.Functions.ILike(f.Name, pattern) || EF.Functions.ILike(f.Code, pattern));
        }
        return Project(query).OrderBy(f => f.Name).ToListAsync();
    }

    public async Task<FeeCategoryResponseDto> GetAsync(int id) =>
        await Project(context.FeeCategories.AsNoTracking().Where(f => f.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Fee category not found.");

    public async Task<FeeCategoryResponseDto> CreateAsync(FeeCategoryCreateDto dto, Actor actor)
    {
        var category = new FeeCategory { IsActive = true };
        await ApplyAsync(category, dto);
        category.Prices.Add(NewPrice(dto, actor));
        context.FeeCategories.Add(category);
        await NotifyAsync(actor, $"Khoản thu mới: {category.Name}",
            $"đã tạo khoản thu \"{category.Name}\" — {dto.UnitPrice:N0} đ/{category.Unit} ({(category.IsMandatory ? "bắt buộc" : "tự nguyện")}).", "info");
        await context.SaveChangesAsync();
        return await GetAsync(category.Id);
    }

    /// <summary>Đơn giá khác với giá đang áp dụng ở ngày hiệu lực → thêm dòng giá mới; giá cũ giữ lại làm lịch sử.</summary>
    public async Task UpdateAsync(int id, FeeCategoryUpdateDto dto, Actor actor)
    {
        var category = await FindAsync(id);
        var wasActive = category.IsActive;
        await ApplyAsync(category, dto);
        category.IsActive = dto.IsActive;

        var price = NewPrice(dto, actor);
        var asOf = dto.EffectiveFrom.HasValue ? price.EffectiveFrom : VnClock.Today;
        var oldPrice = await PriceAtAsync(id, asOf);
        if (oldPrice != price.UnitPrice)
        {
            category.Prices.Add(price);
            await events.PublishAsync(new FeePriceChanged(category, oldPrice ?? 0m, price, actor));
        }
        if (wasActive && !dto.IsActive)
            await NotifyDeactivatedAsync(category, actor);
        await context.SaveChangesAsync();
    }

    /// <summary>Đơn giá có hiệu lực ở ngày đầu tiên của kỳ thu.</summary>
    public async Task<decimal> PriceForPeriodAsync(FeeCategory category, int month, int year) =>
        await PriceAtAsync(category.Id, VnClock.StartOfMonth(year, month))
        ?? throw BusinessException.Conflict($"Khoản thu \"{category.Name}\" chưa có đơn giá áp dụng cho kỳ {month:00}/{year}.");

    private Task<decimal?> PriceAtAsync(int categoryId, DateTime day) =>
        context.FeePrices
            .Where(p => p.FeeCategoryId == categoryId && p.EffectiveFrom <= day)
            .OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id)
            .Select(p => (decimal?)p.UnitPrice)
            .FirstOrDefaultAsync();

    private static FeePrice NewPrice(FeeCategoryCreateDto dto, Actor actor) => new()
    {
        UnitPrice = Money.Round(dto.UnitPrice),
        EffectiveFrom = dto.EffectiveFrom.HasValue
            ? VnClock.AsDate(dto.EffectiveFrom.Value)
            : VnClock.StartOfMonth(VnClock.Today.Year, VnClock.Today.Month),
        CreatedByUserId = actor.Id
    };

    public async Task DeactivateAsync(int id, Actor actor)
    {
        var category = await FindAsync(id);
        if (!category.IsActive)
            return;
        category.IsActive = false;
        await NotifyDeactivatedAsync(category, actor);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id, Actor actor)
    {
        var category = await FindAsync(id);
        if (await context.FeeCharges.AnyAsync(f => f.FeeCategoryId == id))
            throw BusinessException.Conflict("Cannot delete a fee category referenced by fee charges.");
        if (await context.DonationCampaigns.AnyAsync(c => c.FeeCategoryId == id))
            throw BusinessException.Conflict("Không thể xóa quỹ đã có đợt quyên góp.");
        context.FeeCategories.Remove(category);
        await NotifyAsync(actor, $"Đã xóa khoản thu: {category.Name}", $"đã xóa khoản thu \"{category.Name}\".", "danger");
        await context.SaveChangesAsync();
    }

    private async Task<FeeCategory> FindAsync(int id) =>
        await context.FeeCategories.FirstOrDefaultAsync(f => f.Id == id)
        ?? throw BusinessException.NotFound("Fee category not found.");

    private async Task ApplyAsync(FeeCategory category, FeeCategoryCreateDto dto)
    {
        var name = dto.Name.Trim();
        if (await context.FeeCategories.AnyAsync(f => f.Id != category.Id && f.Name.ToLower() == name.ToLower()))
            throw BusinessException.Conflict("Fee category name already exists.");
        var code = dto.Code.Trim().ToUpperInvariant();
        if (await context.FeeCategories.AnyAsync(f => f.Id != category.Id && f.Code == code))
            throw BusinessException.Conflict($"Mã khoản thu {code} đã tồn tại.");
        if (dto.IsMandatory == (dto.CalculationMethod == CalculationMethods.Voluntary))
            throw BusinessException.Invalid("Khoản tự nguyện phải dùng cách tính \"Tự nguyện\"; khoản bắt buộc thì không.");
        if (category.Id != 0 && category.IsMandatory != dto.IsMandatory &&
            (await context.FeeCharges.AnyAsync(c => c.FeeCategoryId == category.Id) ||
             await context.DonationCampaigns.AnyAsync(c => c.FeeCategoryId == category.Id)))
            throw BusinessException.Conflict("Không thể đổi giữa bắt buộc và tự nguyện khi khoản thu đã được sử dụng.");

        category.Code = code;
        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        category.Unit = dto.Unit.Trim();
        category.CalculationMethod = dto.CalculationMethod;
        category.IsMandatory = dto.IsMandatory;
    }

    private Task NotifyDeactivatedAsync(FeeCategory category, Actor actor) =>
        NotifyAsync(actor, $"Ngừng áp dụng: {category.Name}", $"đã ngừng áp dụng khoản thu \"{category.Name}\".", "warning");

    private Task NotifyAsync(Actor actor, string title, string action, string severity) =>
        notifications.NotifyStaffAsync(actor.Id, "FeeCategory", title, $"{actor.Name} {action}", "/fee-categories", severity);

    private IQueryable<FeeCategoryResponseDto> Project(IQueryable<FeeCategory> query)
    {
        var today = VnClock.Today;
        return query.Select(f => new FeeCategoryResponseDto
        {
            Id = f.Id,
            Code = f.Code,
            Name = f.Name,
            Description = f.Description,
            Unit = f.Unit,
            UnitPrice = f.Prices.Where(p => p.EffectiveFrom <= today)
                            .OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id)
                            .Select(p => (decimal?)p.UnitPrice).FirstOrDefault()
                        ?? f.Prices.OrderBy(p => p.EffectiveFrom).ThenByDescending(p => p.Id).Select(p => p.UnitPrice).FirstOrDefault(),
            Prices = f.Prices.OrderByDescending(p => p.EffectiveFrom).ThenByDescending(p => p.Id)
                .Select(p => new FeePriceDto
                {
                    UnitPrice = p.UnitPrice,
                    EffectiveFrom = p.EffectiveFrom,
                    CreatedAt = p.CreatedAt,
                    CreatedBy = context.Users.Where(u => u.Id == p.CreatedByUserId).Select(u => u.FullName).FirstOrDefault()
                }).ToList(),
            CalculationMethod = f.CalculationMethod,
            IsMandatory = f.IsMandatory,
            IsActive = f.IsActive
        });
    }
}
