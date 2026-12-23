using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Danh mục khoản thu (PBI-006 → PBI-010).</summary>
public sealed class FeeCategoryService(AppDbContext context, NotificationService notifications)
{
    public Task<List<FeeCategoryResponseDto>> ListAsync(bool? isActive, string? name)
    {
        var query = context.FeeCategories.AsNoTracking();
        if (isActive.HasValue)
            query = query.Where(f => f.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(name))
        {
            var pattern = TextNormalizer.LikePattern(name.Trim());
            query = query.Where(f => EF.Functions.ILike(f.Name, pattern));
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
        category.UnitPrice = dto.UnitPrice;
        context.FeeCategories.Add(category);
        await NotifyAsync(actor, $"Khoản thu mới: {category.Name}",
            $"đã tạo khoản thu \"{category.Name}\" — {dto.UnitPrice:N0} đ/{category.Unit} ({(category.IsMandatory ? "bắt buộc" : "tự nguyện")}).", "info");
        await context.SaveChangesAsync();
        return await GetAsync(category.Id);
    }

    public async Task UpdateAsync(int id, FeeCategoryUpdateDto dto, Actor actor)
    {
        var category = await FindAsync(id);
        var wasActive = category.IsActive;
        var oldPrice = category.UnitPrice;
        await ApplyAsync(category, dto);
        category.IsActive = dto.IsActive;
        category.UnitPrice = dto.UnitPrice;

        if (oldPrice != dto.UnitPrice)
            await NotifyAsync(actor, $"Đổi đơn giá: {category.Name}",
                $"đã đổi đơn giá \"{category.Name}\" từ {oldPrice:N0} đ thành {dto.UnitPrice:N0} đ/{category.Unit}. Chỉ áp dụng cho khoản phải thu sinh sau thời điểm này.", "warning");
        if (wasActive && !dto.IsActive)
            await NotifyDeactivatedAsync(category, actor);
        await context.SaveChangesAsync();
    }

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

        category.Name = name;
        category.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        category.Unit = dto.Unit.Trim();
        category.CalculationMethod = dto.CalculationMethod.Trim();
        category.IsMandatory = dto.IsMandatory;
    }

    private Task NotifyDeactivatedAsync(FeeCategory category, Actor actor) =>
        NotifyAsync(actor, $"Ngừng áp dụng: {category.Name}", $"đã ngừng áp dụng khoản thu \"{category.Name}\".", "warning");

    private Task NotifyAsync(Actor actor, string title, string action, string severity) =>
        notifications.NotifyStaffAsync(actor.Id, "FeeCategory", title, $"{actor.Name} {action}", "/fee-categories", severity);

    private static IQueryable<FeeCategoryResponseDto> Project(IQueryable<FeeCategory> query) =>
        query.Select(f => new FeeCategoryResponseDto
        {
            Id = f.Id,
            Name = f.Name,
            Description = f.Description,
            Unit = f.Unit,
            UnitPrice = f.UnitPrice,
            CalculationMethod = f.CalculationMethod,
            IsMandatory = f.IsMandatory,
            IsActive = f.IsActive
        });
}
