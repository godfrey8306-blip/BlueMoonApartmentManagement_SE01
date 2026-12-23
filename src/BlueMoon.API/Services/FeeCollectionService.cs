using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Đợt thu theo tháng và giấy báo phí (US-006, PBI-012).</summary>
public sealed class FeeCollectionService(AppDbContext context, NotificationService notifications)
{
    public Task<List<FeeCollectionResponseDto>> ListAsync(int? month, int? year, string? status)
    {
        var query = context.FeeCollections.AsNoTracking();
        if (month.HasValue)
            query = query.Where(c => c.Month == month.Value);
        if (year.HasValue)
            query = query.Where(c => c.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status.Trim());

        return Project(query)
            .OrderByDescending(c => c.Year)
            .ThenByDescending(c => c.Month)
            .ThenBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<FeeCollectionResponseDto> GetAsync(int id) =>
        await Project(context.FeeCollections.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Fee collection not found.");

    public async Task<FeeCollectionResponseDto> CreateAsync(FeeCollectionCreateDto dto, Actor actor)
    {
        await EnsureActiveStaffAsync(actor);
        if (await HasDuplicatePeriod(dto.Month, dto.Year))
            throw BusinessException.Conflict("A fee collection already exists for this month and year.");

        var collection = new FeeCollection
        {
            Name = dto.Name.Trim(),
            Month = dto.Month,
            Year = dto.Year,
            DueDate = dto.DueDate.HasValue ? VnClock.AsDate(dto.DueDate.Value) : VnClock.EndOfMonth(dto.Year, dto.Month),
            CreatedByUserId = actor.Id,
            Status = "Open"
        };
        context.FeeCollections.Add(collection);
        await notifications.NotifyStaffAsync(actor.Id, "FeeCollection",
            $"Mở đợt thu: {collection.Name}",
            $"{actor.Name} đã tạo đợt thu {collection.Month:00}/{collection.Year}, hạn nộp {collection.DueDate:dd/MM/yyyy}.",
            "/fee-collections");
        await context.SaveChangesAsync();
        return await GetAsync(collection.Id);
    }

    /// <summary>
    /// Sửa đợt thu. Đổi hạn nộp kéo theo các khoản đang dùng hạn mặc định; tất cả nằm trong một transaction
    /// để không xảy ra cảnh khoản phải thu đã đổi hạn mà đợt thu thì chưa (BUG-02).
    /// </summary>
    public async Task UpdateAsync(int id, FeeCollectionUpdateDto dto, Actor actor)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var collection = await LockAsync(id);

        if (await HasDuplicatePeriod(dto.Month, dto.Year, id))
            throw BusinessException.Conflict("A fee collection already exists for this month and year.");
        if ((collection.Month != dto.Month || collection.Year != dto.Year) &&
            await context.FeeCharges.AnyAsync(c => c.FeeCollectionId == id))
            throw BusinessException.Conflict("The period cannot be changed after fee charges have been created.");

        if (dto.DueDate.HasValue && VnClock.AsDate(dto.DueDate.Value) is var newDue && newDue != collection.DueDate)
        {
            var oldDue = collection.DueDate;
            await context.FeeCharges
                .Where(c => c.FeeCollectionId == id && c.DueDate == oldDue)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.DueDate, newDue));
            collection.DueDate = newDue;
            await notifications.NotifyStaffAsync(actor.Id, "FeeCollection",
                $"Đổi hạn nộp: {collection.Name}",
                $"{actor.Name} đã đổi hạn nộp từ {oldDue:dd/MM/yyyy} thành {newDue:dd/MM/yyyy}.",
                "/fee-collections", "warning");
        }

        collection.Name = dto.Name.Trim();
        collection.Month = dto.Month;
        collection.Year = dto.Year;
        await ChangeStatusAsync(collection, dto.Status, actor);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task UpdateStatusAsync(int id, string status, Actor actor)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var collection = await LockAsync(id);
        await ChangeStatusAsync(collection, status, actor);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task DeleteAsync(int id, Actor actor)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var collection = await LockAsync(id);
        if (await context.FeeCharges.AnyAsync(c => c.FeeCollectionId == id))
            throw BusinessException.Conflict("Cannot delete a fee collection referenced by fee charges.");
        if (await context.FeeNotices.AnyAsync(n => n.FeeCollectionId == id))
            throw BusinessException.Conflict("Không thể xóa đợt thu đã phát hành giấy báo phí.");

        context.FeeCollections.Remove(collection);
        await notifications.NotifyStaffAsync(actor.Id, "FeeCollection",
            $"Đã xóa đợt thu: {collection.Name}", $"{actor.Name} đã xóa đợt thu {collection.Month:00}/{collection.Year}.",
            "/fee-collections", "danger");
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    /// <summary>Phát hành giấy báo phí: mỗi căn có khoản phải thu một FeeNotice, tài khoản cư dân của căn nhận thông báo.</summary>
    public async Task<IssueResultDto> IssueNoticesAsync(int id, IssueNoticesRequestDto? dto, Actor actor)
    {
        await EnsureActiveStaffAsync(actor);
        var collection = await context.FeeCollections.FirstOrDefaultAsync(c => c.Id == id);
        if (collection is null)
            throw BusinessException.NotFound("Fee collection not found.");
        if (collection.Status == "Cancelled")
            throw BusinessException.Conflict("Đợt thu đã hủy, không thể phát hành giấy báo.");

        var perApartment = await context.FeeCharges
            .Where(c => c.FeeCollectionId == id)
            .GroupBy(c => c.ApartmentId)
            .Select(g => new
            {
                ApartmentId = g.Key,
                Total = g.Sum(c => c.Amount),
                Outstanding = g.Sum(c => c.Amount - c.PaidAmount),
                DueDate = g.Max(c => c.DueDate)
            })
            .ToListAsync();
        if (perApartment.Count == 0)
            throw BusinessException.Conflict("Đợt thu chưa có khoản phải thu nào để phát hành giấy báo.");

        var alreadyIssued = dto?.Reissue == true
            ? new HashSet<int>()
            : (await context.FeeNotices
                .Where(n => n.FeeCollectionId == id && n.Type == "Notice")
                .Select(n => n.ApartmentId)
                .ToListAsync()).ToHashSet();

        var issued = 0;
        var notified = 0;
        decimal total = 0;
        foreach (var row in perApartment.Where(r => !alreadyIssued.Contains(r.ApartmentId)))
        {
            var due = row.DueDate ?? collection.DueDate;
            context.FeeNotices.Add(new FeeNotice
            {
                FeeCollectionId = id,
                ApartmentId = row.ApartmentId,
                Type = "Notice",
                TotalAmount = row.Total,
                OutstandingAmount = row.Outstanding,
                DueDate = due,
                Message = string.IsNullOrWhiteSpace(dto?.Message) ? null : dto!.Message!.Trim(),
                IssuedByUserId = actor.Id
            });
            notified += await notifications.NotifyApartmentAsync(row.ApartmentId, actor.Id, "FeeNotice",
                $"Giấy báo phí {collection.Month:00}/{collection.Year}",
                $"Số tiền phải nộp kỳ {collection.Month:00}/{collection.Year}: {row.Total:N0} đ" +
                (row.Outstanding < row.Total ? $" (còn {row.Outstanding:N0} đ)" : string.Empty) +
                $". Hạn nộp: {due:dd/MM/yyyy}." +
                (string.IsNullOrWhiteSpace(dto?.Message) ? string.Empty : $" {dto!.Message!.Trim()}"),
                "/portal/notices", "warning");
            issued++;
            total += row.Total;
        }

        if (issued > 0)
        {
            await notifications.NotifyStaffAsync(actor.Id, "FeeNotice",
                $"Đã phát hành giấy báo phí: {collection.Name}",
                $"{actor.Name} đã phát hành {issued} giấy báo phí, tổng {total:N0} đ.",
                $"/fee-collections/{id}/notices");
        }
        await context.SaveChangesAsync();

        return new IssueResultDto
        {
            NoticeCount = issued,
            SkippedCount = perApartment.Count - issued,
            NotifiedAccountCount = notified,
            TotalAmount = total
        };
    }

    public async Task<List<FeeNoticeDto>> NoticesAsync(int id, string? type, string? building, string? q)
    {
        if (!await context.FeeCollections.AnyAsync(c => c.Id == id))
            throw BusinessException.NotFound("Fee collection not found.");
        return await FeeNoticeQueries.Load(context, n => n.FeeCollectionId == id, type, building, q);
    }

    private async Task<FeeCollection> LockAsync(int id) =>
        (await context.FeeCollections
            .FromSql($"""SELECT * FROM "FeeCollections" WHERE "Id" = {id} FOR UPDATE""")
            .ToListAsync()).SingleOrDefault() ?? throw BusinessException.NotFound("Fee collection not found.");

    private async Task ChangeStatusAsync(FeeCollection collection, string newStatus, Actor actor)
    {
        var oldStatus = collection.Status;
        if (oldStatus == newStatus)
            return;
        if (newStatus == "Cancelled" && await context.PaymentDetails.AnyAsync(d => d.FeeCharge!.FeeCollectionId == collection.Id))
            throw BusinessException.Conflict("Không thể hủy đợt thu đã có thanh toán. Hãy đóng đợt thu thay vì hủy.");
        collection.Status = newStatus;
        await NotifyStatusChange(collection, oldStatus, actor);
    }

    private async Task EnsureActiveStaffAsync(Actor actor)
    {
        if (!await context.Users.AnyAsync(u => u.Id == actor.Id && u.IsActive && (u.Role == Roles.Admin || u.Role == Roles.Accountant)))
            throw BusinessException.Unauthorized("Authenticated active staff user is required.");
    }

    private async Task NotifyStatusChange(FeeCollection collection, string oldStatus, Actor actor)
    {
        var (title, severity) = collection.Status switch
        {
            "Closed" => ($"Đã đóng đợt thu: {collection.Name}", "info"),
            "Cancelled" => ($"Đã hủy đợt thu: {collection.Name}", "danger"),
            _ => ($"Mở lại đợt thu: {collection.Name}", "warning")
        };
        var outstanding = await context.FeeCharges
            .Where(c => c.FeeCollectionId == collection.Id)
            .SumAsync(c => (decimal?)(c.Amount - c.PaidAmount)) ?? 0m;
        await notifications.NotifyStaffAsync(actor.Id, "FeeCollection", title,
            $"{actor.Name} đã chuyển trạng thái từ {oldStatus} sang {collection.Status}." +
            (outstanding > 0 ? $" Còn nợ {outstanding:N0} đ." : string.Empty),
            "/fee-collections", severity);
    }

    private IQueryable<FeeCollectionResponseDto> Project(IQueryable<FeeCollection> query) =>
        query.Select(c => new FeeCollectionResponseDto
        {
            Id = c.Id,
            Name = c.Name,
            Month = c.Month,
            Year = c.Year,
            CreatedAt = c.CreatedAt,
            CreatedByUserId = c.CreatedByUserId,
            CreatedByUsername = context.Users
                .Where(u => u.Id == c.CreatedByUserId)
                .Select(u => u.Username)
                .FirstOrDefault() ?? string.Empty,
            Status = c.Status,
            DueDate = c.DueDate,
            ChargeCount = c.FeeCharges.Count,
            NoticeCount = context.FeeNotices.Count(n => n.FeeCollectionId == c.Id && n.Type == "Notice")
        });

    private Task<bool> HasDuplicatePeriod(int month, int year, int? excludedId = null)
    {
        var query = context.FeeCollections.Where(c => c.Month == month && c.Year == year);
        if (excludedId.HasValue)
            query = query.Where(c => c.Id != excludedId.Value);
        return query.AnyAsync();
    }
}
