using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using BlueMoon.API.Services.Events;
using BlueMoon.API.Services.Fees;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Lập khoản phải thu, theo dõi công nợ, nhắc nợ (PBI-011, PBI-014, PBI-015).</summary>
public sealed class FeeChargeService(
    AppDbContext context,
    NotificationService notifications,
    FeeCategoryService categories,
    FeeCalculatorSelector calculators,
    DomainEventPublisher events)
{
    private static readonly string[] InactiveResidentStatuses = ["MovedOut", "TemporarilyAbsent", "Deceased"];

    public IQueryable<FeeCharge> Search(FeeChargeFilter filter)
    {
        var query = context.FeeCharges.AsNoTracking();

        if (filter.FeeCollectionId.HasValue)
            query = query.Where(c => c.FeeCollectionId == filter.FeeCollectionId);
        if (filter.ApartmentId.HasValue)
            query = query.Where(c => c.ApartmentId == filter.ApartmentId);
        if (filter.FeeCategoryId.HasValue)
            query = query.Where(c => c.FeeCategoryId == filter.FeeCategoryId);
        if (!string.IsNullOrWhiteSpace(filter.Status))
            query = query.Where(c => c.Status == filter.Status);
        if (!string.IsNullOrWhiteSpace(filter.Building))
            query = query.Where(c => c.Apartment!.Building == filter.Building.Trim());
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var pattern = TextNormalizer.LikePattern(filter.Q.Trim());
            var plain = TextNormalizer.LikePattern(TextNormalizer.Normalize(filter.Q));
            query = query.Where(c =>
                EF.Functions.ILike(c.Apartment!.ApartmentCode, pattern) ||
                c.Apartment.Households.Any(h => h.IsActive &&
                    (EF.Functions.ILike(h.HouseholdCode, pattern) ||
                     h.Residents.Any(r => r.IsHouseholdHead && EF.Functions.ILike(r.SearchName, plain)))));
        }

        var today = VnClock.Today;
        // Khoản thuộc đợt thu đã hủy không còn là công nợ (BUG-03)
        if (filter.Outstanding == true || filter.Overdue == true || filter.DueSoon == true)
            query = query.Where(c => c.FeeCollection!.Status != "Cancelled");
        if (filter.Outstanding == true)
            query = query.Where(c => c.Amount > c.PaidAmount);
        if (filter.Overdue == true)
            query = query.Where(c => c.Amount > c.PaidAmount && c.DueDate != null && c.DueDate < today);
        if (filter.Overdue == false)
            query = query.Where(c => !(c.Amount > c.PaidAmount && c.DueDate != null && c.DueDate < today));
        if (filter.DueSoon == true)
        {
            var soon = today.AddDays(7);
            query = query.Where(c => c.Amount > c.PaidAmount && c.DueDate != null && c.DueDate >= today && c.DueDate <= soon);
        }
        if (filter.DueFrom.HasValue)
            query = query.Where(c => c.DueDate >= VnClock.AsDate(filter.DueFrom.Value));
        if (filter.DueTo.HasValue)
            query = query.Where(c => c.DueDate <= VnClock.AsDate(filter.DueTo.Value));

        return query;
    }

    public async Task<FeeChargeResponseDto> GetAsync(int id) =>
        await Project(context.FeeCharges.AsNoTracking().Where(c => c.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Không tìm thấy khoản phải thu.");

    public async Task<FeeChargeDebtSummaryDto> DebtOfApartmentAsync(int apartmentId, int? feeCollectionId, string? status)
    {
        var apartmentCode = await context.Apartments.Where(a => a.Id == apartmentId).Select(a => a.ApartmentCode).FirstOrDefaultAsync()
            ?? throw BusinessException.NotFound("Apartment not found.");
        var charges = await Project(Search(new FeeChargeFilter { ApartmentId = apartmentId, FeeCollectionId = feeCollectionId, Status = status }))
            .OrderBy(c => c.DueDate).ThenBy(c => c.Id)
            .ToListAsync();

        return new FeeChargeDebtSummaryDto
        {
            ApartmentId = apartmentId,
            ApartmentCode = apartmentCode,
            FeeCollectionId = feeCollectionId,
            TotalAmount = charges.Sum(c => c.TotalAmount),
            PaidAmount = charges.Sum(c => c.PaidAmount),
            OutstandingAmount = charges.Sum(c => c.OutstandingAmount),
            ChargeCount = charges.Count,
            Charges = charges
        };
    }

    /// <summary>
    /// Khóa các khoản phải thu tới hết transaction hiện tại (SELECT … FOR UPDATE, theo thứ tự Id để không deadlock).
    /// Đợt thu được khóa chia sẻ trước, nên không thể bị hủy trong lúc đang thu tiền.
    /// </summary>
    public async Task<List<FeeCharge>> LockAsync(IEnumerable<int> chargeIds)
    {
        var ids = chargeIds.ToArray();
        await context.FeeCollections
            .FromSql($"""
                SELECT * FROM "FeeCollections"
                WHERE "Id" IN (SELECT "FeeCollectionId" FROM "FeeCharges" WHERE "Id" = ANY({ids}))
                ORDER BY "Id" FOR SHARE
                """)
            .ToListAsync();
        var charges = await context.FeeCharges
            .FromSql($"""SELECT * FROM "FeeCharges" WHERE "Id" = ANY({ids}) ORDER BY "Id" FOR UPDATE""")
            .ToListAsync();
        var categoryIds = charges.Select(c => c.FeeCategoryId).Distinct().ToList();
        await context.FeeCategories.Where(c => categoryIds.Contains(c.Id)).LoadAsync();
        return charges;
    }

    public async Task<FeeChargeResponseDto> CreateAsync(FeeChargeCreateDto dto)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var (collection, category) = await OpenCollectionAndCategoryAsync(dto.FeeCollectionId, dto.FeeCategoryId);
        // Khoản thu hộ không có đơn giá để nhân; dùng selector để báo đúng hướng dẫn
        calculators.For(category);
        if (!await context.Apartments.AnyAsync(a => a.Id == dto.ApartmentId))
            throw BusinessException.NotFound("Apartment not found.");
        if (await context.FeeCharges.AnyAsync(c => c.FeeCollectionId == collection.Id &&
                c.ApartmentId == dto.ApartmentId && c.FeeCategoryId == category.Id))
            throw BusinessException.Conflict("A fee charge already exists for this apartment, collection, and category.");

        var charge = FeeCharge.Create(collection.Id, dto.ApartmentId, category.Id, dto.Quantity,
            await categories.PriceForPeriodAsync(category, collection.Month, collection.Year), DueDateOf(dto.DueDate, collection));
        context.FeeCharges.Add(charge);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return await GetAsync(charge.Id);
    }

    /// <summary>
    /// Sinh danh sách phải thu cho mọi căn hộ theo đợt + khoản thu. Preview=true chỉ tính toán.
    /// Căn đã có khoản thì bỏ qua; toàn bộ được ghi trong một transaction.
    /// </summary>
    public async Task<FeeChargeGenerateResultDto> GenerateAsync(FeeChargeGenerateDto dto, Actor actor)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var (collection, category) = await OpenCollectionAndCategoryAsync(dto.FeeCollectionId, dto.FeeCategoryId);
        var calculator = calculators.For(category);
        if (dto.Mode == "fixed" && dto.FixedQuantity is null)
            throw BusinessException.Invalid("Cần nhập số lượng cố định.");

        // Xe được tính nếu có gửi ít nhất một ngày trong kỳ; đăng ký lại cùng biển số vẫn tính một lần
        var periodStart = VnClock.StartOfMonth(collection.Year, collection.Month);
        var periodEnd = VnClock.EndOfMonth(collection.Year, collection.Month);
        var vehicles = (await context.Vehicles.AsNoTracking()
                .Where(v => v.StartDate <= periodEnd && (v.EndDate == null || v.EndDate >= periodStart))
                .Select(v => new { v.ApartmentId, v.VehicleType, v.LicensePlate })
                .Distinct()
                .ToListAsync())
            .ToLookup(v => (v.ApartmentId, v.VehicleType));

        var apartments = await context.Apartments.AsNoTracking()
            .Where(a => !dto.OnlyOccupied || a.Households.Any(h => h.IsActive))
            .OrderBy(a => a.Building).ThenBy(a => a.Floor).ThenBy(a => a.ApartmentCode)
            .Select(a => new
            {
                a.Id,
                a.ApartmentCode,
                a.Building,
                a.Area,
                Residents = a.Households.Where(h => h.IsActive)
                    .SelectMany(h => h.Residents)
                    .Count(r => !InactiveResidentStatuses.Contains(r.Status)),
                HouseholdCode = a.Households.Where(h => h.IsActive).Select(h => h.HouseholdCode).FirstOrDefault(),
                HeadOfHousehold = a.Households.Where(h => h.IsActive)
                    .SelectMany(h => h.Residents)
                    .Where(r => r.IsHouseholdHead)
                    .Select(r => r.FullName)
                    .FirstOrDefault()
            })
            .ToListAsync();

        var existing = (await context.FeeCharges
            .Where(c => c.FeeCollectionId == dto.FeeCollectionId && c.FeeCategoryId == dto.FeeCategoryId)
            .Select(c => c.ApartmentId)
            .ToListAsync()).ToHashSet();

        var unitPrice = await categories.PriceForPeriodAsync(category, collection.Month, collection.Year);
        var rows = new List<FeeChargeGenerateRowDto>();
        foreach (var a in apartments)
        {
            var quantity = dto.Mode == "fixed"
                ? dto.FixedQuantity!.Value
                : calculator.QuantityFor(new BillingContext(a.Area, a.Residents,
                    vehicles[(a.Id, Vehicle.Motorbike)].Count(), vehicles[(a.Id, Vehicle.Car)].Count()));
            if (quantity < 0.01m)
                continue;
            rows.Add(new FeeChargeGenerateRowDto
            {
                ApartmentId = a.Id,
                ApartmentCode = a.ApartmentCode,
                Building = a.Building,
                HouseholdCode = a.HouseholdCode,
                HeadOfHousehold = a.HeadOfHousehold,
                Quantity = quantity,
                Amount = Money.Round(quantity * unitPrice),
                Exists = existing.Contains(a.Id)
            });
        }

        var dueDate = DueDateOf(dto.DueDate, collection);
        var toCreate = rows.Where(r => !r.Exists).ToList();
        var result = new FeeChargeGenerateResultDto
        {
            Preview = dto.Preview,
            ApartmentCount = rows.Count,
            ExistingCount = rows.Count - toCreate.Count,
            CreatedCount = dto.Preview ? 0 : toCreate.Count,
            TotalAmount = toCreate.Sum(r => r.Amount),
            UnitPrice = unitPrice,
            DueDate = dueDate,
            Rows = rows
        };
        if (dto.Preview || toCreate.Count == 0)
            return result;

        context.FeeCharges.AddRange(toCreate.Select(r =>
            FeeCharge.Create(collection.Id, r.ApartmentId, category.Id, r.Quantity, unitPrice, dueDate)));
        await events.PublishAsync(new ChargesGenerated(collection, category, toCreate.Count, result.TotalAmount, dueDate, actor));
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return result;
    }

    /// <summary>
    /// Thu hộ điện, nước, internet: lập khoản phải thu từ danh sách hóa đơn của nhà cung cấp.
    /// Còn dòng lỗi thì không ghi gì cả, để không bỏ sót hóa đơn mà người nhập không biết.
    /// </summary>
    public async Task<ProviderBillResultDto> ImportProviderBillsAsync(ProviderBillImportDto dto, Actor actor)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var (collection, category) = await OpenCollectionAndCategoryAsync(dto.FeeCollectionId, dto.FeeCategoryId);
        if (category.CalculationMethod != CalculationMethods.ProviderBill)
            throw BusinessException.Conflict($"\"{category.Name}\" không phải khoản thu hộ theo hóa đơn nhà cung cấp.");

        var codes = dto.Rows.Select(r => r.ApartmentCode.Trim().ToUpperInvariant()).ToList();
        var apartments = await context.Apartments.AsNoTracking()
            .Where(a => codes.Contains(a.ApartmentCode.ToUpper()))
            .ToDictionaryAsync(a => a.ApartmentCode.ToUpperInvariant(), a => a.Id);
        var existing = (await context.FeeCharges
            .Where(c => c.FeeCollectionId == collection.Id && c.FeeCategoryId == category.Id)
            .Select(c => c.ApartmentId)
            .ToListAsync()).ToHashSet();

        var seen = new HashSet<string>();
        var rows = dto.Rows.Select((row, i) => new ProviderBillRowResultDto
        {
            Line = i + 1,
            ApartmentCode = codes[i],
            Amount = Money.Round(row.Amount),
            Error = !apartments.TryGetValue(codes[i], out var apartmentId) ? "Không có căn hộ này"
                : !seen.Add(codes[i]) ? "Căn hộ bị lặp trong danh sách"
                : Money.Round(row.Amount) <= 0m ? "Số tiền phải lớn hơn 0"
                : row.Amount > 1_000_000_000_000m ? "Số tiền quá lớn"
                : existing.Contains(apartmentId) ? "Đã có khoản này trong đợt thu"
                : null
        }).ToList();

        var dueDate = DueDateOf(dto.DueDate, collection);
        var result = new ProviderBillResultDto
        {
            Preview = dto.Preview,
            ErrorCount = rows.Count(r => r.Error != null),
            TotalAmount = rows.Where(r => r.Error == null).Sum(r => r.Amount),
            DueDate = dueDate,
            Rows = rows
        };
        if (dto.Preview)
            return result;
        if (result.ErrorCount > 0)
            throw BusinessException.Invalid($"Danh sách còn {result.ErrorCount} dòng lỗi, chưa ghi khoản nào.");

        context.FeeCharges.AddRange(rows.Select(r =>
            FeeCharge.Create(collection.Id, apartments[r.ApartmentCode], category.Id, 1m, r.Amount, dueDate)));
        await events.PublishAsync(new ChargesGenerated(collection, category, rows.Count, result.TotalAmount, dueDate, actor));
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return result;
    }

    /// <summary>Gửi nhắc nợ cho các căn hộ có khoản quá hạn (ghi FeeNotice loại Reminder + thông báo cư dân).</summary>
    public async Task<IssueResultDto> SendRemindersAsync(ReminderRequestDto dto, Actor actor)
    {
        var today = VnClock.Today;
        var query = context.FeeCharges
            .Where(c => c.Amount > c.PaidAmount && c.DueDate != null && c.DueDate < today &&
                        c.FeeCollection!.Status != "Cancelled");
        if (dto.ApartmentIds is { Count: > 0 })
            query = query.Where(c => dto.ApartmentIds.Contains(c.ApartmentId));

        var groups = await query
            .GroupBy(c => new { c.ApartmentId, c.FeeCollectionId })
            .Select(g => new
            {
                g.Key.ApartmentId,
                g.Key.FeeCollectionId,
                Total = g.Sum(c => c.Amount),
                Outstanding = g.Sum(c => c.Amount - c.PaidAmount),
                DueDate = g.Min(c => c.DueDate)
            })
            .ToListAsync();
        if (groups.Count == 0)
            throw BusinessException.Conflict("Không có khoản quá hạn nào để nhắc.");

        var collectionNames = await context.FeeCollections
            .Where(c => groups.Select(g => g.FeeCollectionId).Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => $"{c.Month:00}/{c.Year}");

        var notified = 0;
        foreach (var apartment in groups.GroupBy(g => g.ApartmentId))
        {
            foreach (var g in apartment)
            {
                context.FeeNotices.Add(new FeeNotice
                {
                    FeeCollectionId = g.FeeCollectionId,
                    ApartmentId = g.ApartmentId,
                    Type = "Reminder",
                    TotalAmount = g.Total,
                    OutstandingAmount = g.Outstanding,
                    DueDate = g.DueDate!.Value,
                    Message = string.IsNullOrWhiteSpace(dto.Message) ? null : dto.Message.Trim(),
                    IssuedByUserId = actor.Id
                });
            }

            var totalOutstanding = apartment.Sum(g => g.Outstanding);
            var periods = string.Join(", ", apartment.Select(g => collectionNames.GetValueOrDefault(g.FeeCollectionId, "?")));
            var maxDays = (today - apartment.Min(g => g.DueDate)!.Value).Days;
            notified += await notifications.NotifyApartmentAsync(apartment.Key, actor.Id, "Reminder",
                "Nhắc nợ phí quá hạn",
                $"Căn hộ của bạn còn nợ {totalOutstanding:N0} đ đã quá hạn (kỳ {periods}, trễ {maxDays} ngày). Vui lòng thanh toán sớm." +
                (string.IsNullOrWhiteSpace(dto.Message) ? string.Empty : $" {dto.Message.Trim()}"),
                "/portal/charges?overdue=true", "danger");
        }

        var apartmentCount = groups.Select(g => g.ApartmentId).Distinct().Count();
        var amount = groups.Sum(g => g.Outstanding);
        await notifications.NotifyStaffAsync(actor.Id, "Reminder",
            "Đã gửi nhắc nợ quá hạn",
            $"{actor.Name} đã nhắc nợ {apartmentCount} căn hộ, tổng quá hạn {amount:N0} đ.",
            "/fee-charges?overdue=true", "warning");
        await context.SaveChangesAsync();

        return new IssueResultDto
        {
            NoticeCount = apartmentCount,
            NotifiedAccountCount = notified,
            TotalAmount = amount
        };
    }

    public async Task UpdateAsync(int id, FeeChargeUpdateDto dto)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var charge = await LockOneAsync(id);
        charge.ChangeQuantity(dto.Quantity);
        if (dto.DueDate.HasValue)
            charge.DueDate = VnClock.AsDate(dto.DueDate.Value);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task DeleteAsync(int id)
    {
        await using var transaction = await context.Database.BeginTransactionAsync();
        var charge = await LockOneAsync(id);
        if (charge.PaidAmount > 0m || await context.PaymentDetails.AnyAsync(d => d.FeeChargeId == id))
            throw BusinessException.Conflict("Cannot delete a fee charge with payment history.");
        context.FeeCharges.Remove(charge);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    private async Task<FeeCharge> LockOneAsync(int id) =>
        (await LockAsync([id])).SingleOrDefault() ?? throw BusinessException.NotFound("Không tìm thấy khoản phải thu.");

    /// <summary>Khóa chia sẻ đợt thu để không bị đóng/hủy trong lúc đang lập khoản phải thu.</summary>
    private async Task<(FeeCollection, FeeCategory)> OpenCollectionAndCategoryAsync(int collectionId, int categoryId)
    {
        var collection = (await context.FeeCollections
            .FromSql($"""SELECT * FROM "FeeCollections" WHERE "Id" = {collectionId} FOR SHARE""")
            .ToListAsync()).SingleOrDefault() ?? throw BusinessException.NotFound("Fee collection not found.");
        if (collection.Status != "Open")
            throw BusinessException.Conflict("Fee charges can only be created in an open fee collection.");

        var category = await context.FeeCategories.FirstOrDefaultAsync(c => c.Id == categoryId)
            ?? throw BusinessException.NotFound("Fee category not found.");
        if (!category.IsActive)
            throw BusinessException.Conflict("The fee category is inactive.");
        if (!category.IsMandatory)
            throw BusinessException.Conflict("Khoản tự nguyện không phải công nợ. Hãy ghi nhận trong trang Đóng góp.");
        return (collection, category);
    }

    private static DateTime DueDateOf(DateTime? requested, FeeCollection collection) =>
        requested.HasValue ? VnClock.AsDate(requested.Value) : collection.DueDate;

    public static IQueryable<FeeChargeResponseDto> Project(IQueryable<FeeCharge> query) =>
        query.Select(c => new FeeChargeResponseDto
        {
            Id = c.Id,
            FeeCollectionId = c.FeeCollectionId,
            FeeCollectionName = c.FeeCollection == null ? string.Empty : c.FeeCollection.Name,
            FeeCollectionMonth = c.FeeCollection == null ? 0 : c.FeeCollection.Month,
            FeeCollectionYear = c.FeeCollection == null ? 0 : c.FeeCollection.Year,
            FeeCollectionStatus = c.FeeCollection == null ? string.Empty : c.FeeCollection.Status,
            ApartmentId = c.ApartmentId,
            ApartmentCode = c.Apartment == null ? string.Empty : c.Apartment.ApartmentCode,
            ApartmentBuilding = c.Apartment == null ? string.Empty : c.Apartment.Building,
            FeeCategoryId = c.FeeCategoryId,
            FeeCategoryName = c.FeeCategory == null ? string.Empty : c.FeeCategory.Name,
            FeeCategoryUnit = c.FeeCategory == null ? string.Empty : c.FeeCategory.Unit,
            CalculationMethod = c.FeeCategory == null ? string.Empty : c.FeeCategory.CalculationMethod,
            Quantity = c.Quantity,
            UnitPrice = c.UnitPrice,
            TotalAmount = c.Amount,
            PaidAmount = c.PaidAmount,
            OutstandingAmount = c.Amount - c.PaidAmount,
            DueDate = c.DueDate,
            Status = c.Status
        });
}
