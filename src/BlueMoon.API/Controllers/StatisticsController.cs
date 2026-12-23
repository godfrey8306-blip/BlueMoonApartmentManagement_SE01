using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Controllers;

/// <summary>Thống kê, báo cáo (EP-004). Ban quản trị và Kế toán.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/search-statistics/statistics")]
public sealed class StatisticsController : ControllerBase
{
    private readonly AppDbContext _context;

    public StatisticsController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("collections")]
    public async Task<ActionResult<IEnumerable<CollectionStatisticsDto>>> CollectionStatistics(
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] string? status)
    {
        var query = _context.FeeCollections.AsNoTracking();
        if (month.HasValue)
            query = query.Where(c => c.Month == month.Value);
        if (year.HasValue)
            query = query.Where(c => c.Year == year.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status.Trim());

        var today = VnClock.Today;
        var rows = await query
            .OrderByDescending(c => c.Year)
            .ThenByDescending(c => c.Month)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Month,
                c.Year,
                c.Status,
                c.DueDate,
                ChargeCount = c.FeeCharges.Count,
                TotalAmount = c.FeeCharges.Sum(f => (decimal?)f.Amount) ?? 0m,
                PaidAmount = c.FeeCharges.Sum(f => (decimal?)f.PaidAmount) ?? 0m,
                OverdueAmount = c.FeeCharges
                    .Where(f => f.DueDate != null && f.DueDate < today)
                    .Sum(f => (decimal?)(f.Amount - f.PaidAmount)) ?? 0m
            })
            .ToListAsync();

        return Ok(rows.Select(c => new CollectionStatisticsDto
        {
            FeeCollectionId = c.Id,
            FeeCollectionName = c.Name,
            Month = c.Month,
            Year = c.Year,
            Status = c.Status,
            DueDate = c.DueDate,
            ChargeCount = c.ChargeCount,
            TotalAmount = c.TotalAmount,
            PaidAmount = c.PaidAmount,
            OutstandingAmount = c.TotalAmount - c.PaidAmount,
            OverdueAmount = c.OverdueAmount,
            CollectionRate = CalculateRate(c.PaidAmount, c.TotalAmount)
        }));
    }

    [HttpGet("financial")]
    public async Task<ActionResult<FinancialStatisticsDto>> FinancialStatistics(
        [FromQuery] int? apartmentId,
        [FromQuery] int? feeCollectionId,
        [FromQuery] int? feeCategoryId,
        [FromQuery] string? building)
    {
        var charges = _context.FeeCharges.AsNoTracking().Where(c => c.FeeCollection!.Status != "Cancelled");
        if (apartmentId.HasValue)
            charges = charges.Where(c => c.ApartmentId == apartmentId.Value);
        if (feeCollectionId.HasValue)
            charges = charges.Where(c => c.FeeCollectionId == feeCollectionId.Value);
        if (feeCategoryId.HasValue)
            charges = charges.Where(c => c.FeeCategoryId == feeCategoryId.Value);
        if (!string.IsNullOrWhiteSpace(building))
            charges = charges.Where(c => c.Apartment!.Building == building.Trim());

        var rows = await charges
            .Select(c => new { c.ApartmentId, c.Amount, c.PaidAmount, c.Status, c.DueDate })
            .ToListAsync();

        var payments = _context.PaymentDetails.AsNoTracking();
        if (apartmentId.HasValue)
            payments = payments.Where(d => d.Payment!.ApartmentId == apartmentId.Value);
        if (feeCollectionId.HasValue)
            payments = payments.Where(d => d.FeeCharge!.FeeCollectionId == feeCollectionId.Value);
        if (feeCategoryId.HasValue)
            payments = payments.Where(d => d.FeeCharge!.FeeCategoryId == feeCategoryId.Value);
        if (!string.IsNullOrWhiteSpace(building))
            payments = payments.Where(d => d.Payment!.Apartment!.Building == building.Trim());

        var overdue = rows.Where(c => VnClock.IsOverdue(c.DueDate, c.Amount - c.PaidAmount)).ToList();
        var soon = VnClock.Today.AddDays(7);

        return Ok(new FinancialStatisticsDto
        {
            ChargeCount = rows.Count,
            PaymentCount = await payments.Select(d => d.PaymentId).Distinct().CountAsync(),
            TotalAmount = rows.Sum(c => c.Amount),
            PaidAmount = rows.Sum(c => c.PaidAmount),
            OutstandingAmount = rows.Sum(c => c.Amount - c.PaidAmount),
            CollectionRate = CalculateRate(rows.Sum(c => c.PaidAmount), rows.Sum(c => c.Amount)),
            UnpaidChargeCount = rows.Count(c => c.Status == "Unpaid"),
            PartiallyPaidChargeCount = rows.Count(c => c.Status == "PartiallyPaid"),
            PaidChargeCount = rows.Count(c => c.Status == "Paid"),
            OverdueChargeCount = overdue.Count,
            OverdueAmount = overdue.Sum(c => c.Amount - c.PaidAmount),
            OverdueApartmentCount = overdue.Select(c => c.ApartmentId).Distinct().Count(),
            DueSoonChargeCount = rows.Count(c => c.Amount > c.PaidAmount && c.DueDate.HasValue &&
                                                 c.DueDate.Value >= VnClock.Today && c.DueDate.Value <= soon)
        });
    }

    [HttpGet("apartments")]
    public async Task<ActionResult<IEnumerable<ApartmentContributionStatisticsDto>>> ApartmentStatistics(
        [FromQuery] int? feeCollectionId,
        [FromQuery] int? apartmentId,
        [FromQuery] string? building,
        [FromQuery] bool? debtOnly,
        [FromQuery] PageQuery paging)
    {
        var charges = _context.FeeCharges.AsNoTracking().Where(c => c.FeeCollection!.Status != "Cancelled");
        if (feeCollectionId.HasValue)
            charges = charges.Where(c => c.FeeCollectionId == feeCollectionId.Value);
        if (apartmentId.HasValue)
            charges = charges.Where(c => c.ApartmentId == apartmentId.Value);
        if (!string.IsNullOrWhiteSpace(building))
            charges = charges.Where(c => c.Apartment!.Building == building.Trim());

        var grouped = charges
            .GroupBy(c => new { c.ApartmentId, c.Apartment!.ApartmentCode })
            .Select(g => new
            {
                g.Key.ApartmentId,
                g.Key.ApartmentCode,
                ChargeCount = g.Count(),
                TotalAmount = g.Sum(c => c.Amount),
                PaidAmount = g.Sum(c => c.PaidAmount)
            });
        if (debtOnly == true)
            grouped = grouped.Where(g => g.TotalAmount > g.PaidAmount);

        var rows = await grouped
            .OrderByDescending(g => g.TotalAmount - g.PaidAmount)
            .ThenBy(g => g.ApartmentCode)
            .ToPagedListAsync(Response, paging);

        return Ok(rows.Select(r => new ApartmentContributionStatisticsDto
        {
            ApartmentId = r.ApartmentId,
            ApartmentCode = r.ApartmentCode,
            ChargeCount = r.ChargeCount,
            TotalAmount = r.TotalAmount,
            PaidAmount = r.PaidAmount,
            OutstandingAmount = r.TotalAmount - r.PaidAmount,
            CollectionRate = CalculateRate(r.PaidAmount, r.TotalAmount)
        }));
    }

    /// <summary>Doanh thu theo ngày thu thực tế, gom theo tháng / quý / năm (US-011, PBI-020).</summary>
    [HttpGet("revenue")]
    public async Task<ActionResult<RevenueReportDto>> Revenue(
        [FromQuery] string groupBy = "month",
        [FromQuery] DateTime? from = null,
        [FromQuery] DateTime? to = null)
    {
        groupBy = groupBy is "quarter" or "year" ? groupBy : "month";
        var toDate = to.HasValue ? VnClock.AsDate(to.Value) : VnClock.Today;
        var fromDate = from.HasValue
            ? VnClock.AsDate(from.Value)
            : groupBy == "year" ? new DateTime(toDate.Year - 4, 1, 1, 0, 0, 0, DateTimeKind.Utc)
            : new DateTime(toDate.Year, toDate.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
        var fromUtc = fromDate.AddHours(-7);
        var toUtc = toDate.AddDays(1).AddHours(-7);

        var details = await _context.PaymentDetails.AsNoTracking()
            .Where(d => d.Payment!.PaymentDate >= fromUtc && d.Payment.PaymentDate < toUtc)
            .Select(d => new
            {
                d.PaymentId,
                d.Payment!.PaymentDate,
                d.Amount,
                d.FeeCharge!.FeeCategoryId,
                CategoryName = d.FeeCharge.FeeCategory!.Name
            })
            .ToListAsync();

        string Key(DateTime utc)
        {
            var day = VnClock.DateOf(utc);
            return groupBy switch
            {
                "year" => $"{day.Year}",
                "quarter" => $"{day.Year}-Q{(day.Month - 1) / 3 + 1}",
                _ => $"{day.Year}-{day.Month:00}"
            };
        }

        string Label(string key) => groupBy switch
        {
            "year" => $"Năm {key}",
            "quarter" => $"Quý {key[^1]}/{key[..4]}",
            _ => $"{key[5..]}/{key[..4]}"
        };

        // Bao gồm cả các kỳ không có doanh thu để biểu đồ liền mạch
        var keys = new List<string>();
        for (var cursor = fromDate; cursor <= toDate; cursor = groupBy == "year" ? cursor.AddYears(1) : cursor.AddMonths(groupBy == "quarter" ? 3 : 1))
        {
            var k = Key(cursor);
            if (!keys.Contains(k)) keys.Add(k);
        }
        var lastKey = Key(toDate);
        if (!keys.Contains(lastKey)) keys.Add(lastKey);

        var grouped = details.GroupBy(d => Key(d.PaymentDate)).ToDictionary(g => g.Key);
        var buckets = keys.Select(k =>
        {
            grouped.TryGetValue(k, out var g);
            return new RevenueBucketDto
            {
                Period = k,
                Label = Label(k),
                Amount = g?.Sum(x => x.Amount) ?? 0m,
                PaymentCount = g?.Select(x => x.PaymentId).Distinct().Count() ?? 0,
                Categories = g?.GroupBy(x => new { x.FeeCategoryId, x.CategoryName })
                    .Select(c => new RevenueByCategoryDto
                    {
                        FeeCategoryId = c.Key.FeeCategoryId,
                        FeeCategoryName = c.Key.CategoryName,
                        Amount = c.Sum(x => x.Amount)
                    })
                    .OrderByDescending(c => c.Amount)
                    .ToList() ?? []
            };
        }).ToList();

        return Ok(new RevenueReportDto
        {
            GroupBy = groupBy,
            From = fromDate,
            To = toDate,
            TotalAmount = details.Sum(d => d.Amount),
            PaymentCount = details.Select(d => d.PaymentId).Distinct().Count(),
            Buckets = buckets
        });
    }

    /// <summary>Báo cáo tuổi nợ quá hạn (US-012, PBI-019).</summary>
    [HttpGet("aging")]
    public async Task<ActionResult<AgingReportDto>> Aging([FromQuery] string? building, [FromQuery] int top = 20)
    {
        var today = VnClock.Today;
        var charges = _context.FeeCharges.AsNoTracking()
            .Where(c => c.Amount > c.PaidAmount && c.FeeCollection!.Status != "Cancelled");
        if (!string.IsNullOrWhiteSpace(building))
            charges = charges.Where(c => c.Apartment!.Building == building.Trim());

        var rows = await charges
            .Select(c => new
            {
                c.ApartmentId,
                c.Apartment!.ApartmentCode,
                c.Apartment.Building,
                Outstanding = c.Amount - c.PaidAmount,
                c.DueDate
            })
            .ToListAsync();

        var overdue = rows
            .Where(r => r.DueDate.HasValue && VnClock.AsDate(r.DueDate.Value) < today)
            .Select(r => new { r.ApartmentId, r.ApartmentCode, r.Building, r.Outstanding, Days = (today - VnClock.AsDate(r.DueDate!.Value)).Days })
            .ToList();

        AgingBucketDto Bucket(string key, string label, Func<int, bool> match)
        {
            var items = overdue.Where(o => match(o.Days)).ToList();
            return new AgingBucketDto
            {
                Key = key,
                Label = label,
                ChargeCount = items.Count,
                ApartmentCount = items.Select(i => i.ApartmentId).Distinct().Count(),
                Amount = items.Sum(i => i.Outstanding)
            };
        }

        var notDue = rows.Where(r => !r.DueDate.HasValue || VnClock.AsDate(r.DueDate.Value) >= today).ToList();
        var buckets = new List<AgingBucketDto>
        {
            new()
            {
                Key = "current",
                Label = "Chưa đến hạn",
                ChargeCount = notDue.Count,
                ApartmentCount = notDue.Select(r => r.ApartmentId).Distinct().Count(),
                Amount = notDue.Sum(r => r.Outstanding)
            },
            Bucket("1-30", "Quá hạn 1–30 ngày", d => d <= 30),
            Bucket("31-60", "Quá hạn 31–60 ngày", d => d is > 30 and <= 60),
            Bucket("60+", "Quá hạn trên 60 ngày", d => d > 60),
        };

        var overdueIds = overdue.Select(o => o.ApartmentId).Distinct().ToList();
        var households = await _context.Households.AsNoTracking()
            .Where(h => h.IsActive && overdueIds.Contains(h.ApartmentId))
            .Select(h => new
            {
                h.ApartmentId,
                h.HouseholdCode,
                Head = h.Residents.Where(r => r.IsHouseholdHead).Select(r => new { r.FullName, r.PhoneNumber }).FirstOrDefault()
            })
            .ToListAsync();
        var lastReminders = await _context.FeeNotices.AsNoTracking()
            .Where(n => n.Type == "Reminder" && overdueIds.Contains(n.ApartmentId))
            .GroupBy(n => n.ApartmentId)
            .Select(g => new { ApartmentId = g.Key, Last = g.Max(n => n.IssuedAt) })
            .ToDictionaryAsync(x => x.ApartmentId, x => x.Last);

        var apartments = overdue
            .GroupBy(o => new { o.ApartmentId, o.ApartmentCode, o.Building })
            .Select(g =>
            {
                var h = households.FirstOrDefault(x => x.ApartmentId == g.Key.ApartmentId);
                return new OverdueApartmentDto
                {
                    ApartmentId = g.Key.ApartmentId,
                    ApartmentCode = g.Key.ApartmentCode,
                    Building = g.Key.Building,
                    HouseholdCode = h?.HouseholdCode,
                    HeadOfHousehold = h?.Head?.FullName,
                    PhoneNumber = h?.Head?.PhoneNumber,
                    ChargeCount = g.Count(),
                    OverdueAmount = g.Sum(x => x.Outstanding),
                    MaxDaysOverdue = g.Max(x => x.Days),
                    LastReminderAt = lastReminders.TryGetValue(g.Key.ApartmentId, out var last) ? last : null
                };
            })
            .OrderByDescending(a => a.OverdueAmount)
            .Take(Math.Clamp(top, 1, 500))
            .ToList();

        return Ok(new AgingReportDto
        {
            TotalOutstanding = rows.Sum(r => r.Outstanding),
            OverdueAmount = overdue.Sum(o => o.Outstanding),
            OverdueApartmentCount = overdueIds.Count,
            Buckets = buckets,
            Apartments = apartments
        });
    }

    private static decimal CalculateRate(decimal paid, decimal total) =>
        total <= 0m ? 0m : decimal.Round(paid / total * 100m, 2, MidpointRounding.AwayFromZero);
}
