using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Controllers;

/// <summary>Tra cứu (EP-004). Ban quản trị và Kế toán.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/search-statistics")]
public sealed class SearchController : ControllerBase
{
    private readonly AppDbContext _context;

    public SearchController(AppDbContext context)
    {
        _context = context;
    }

    // ── Tìm kiếm toàn cục (Ctrl+K) ───────────────────────────

    [HttpGet("global")]
    public async Task<ActionResult<IEnumerable<GlobalSearchItemDto>>> Global([FromQuery] string? q, [FromQuery] int limit = 5)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
            return Ok(Array.Empty<GlobalSearchItemDto>());

        limit = Math.Clamp(limit, 1, 20);
        var raw = TextNormalizer.LikePattern(q.Trim());
        var plain = TextNormalizer.LikePattern(TextNormalizer.Normalize(q));
        var results = new List<GlobalSearchItemDto>();

        results.AddRange(await _context.Apartments.AsNoTracking()
            .Where(a => EF.Functions.ILike(a.ApartmentCode, raw))
            .OrderBy(a => a.ApartmentCode)
            .Take(limit)
            .Select(a => new GlobalSearchItemDto
            {
                Type = "apartment",
                Id = a.Id,
                Title = $"Căn hộ {a.ApartmentCode}",
                Subtitle = "Tòa " + a.Building + " · Tầng " + a.Floor + " · " + a.Status,
                Link = "/apartments?q=" + a.ApartmentCode
            })
            .ToListAsync());

        results.AddRange(await _context.Households.AsNoTracking()
            .Where(h => EF.Functions.ILike(h.HouseholdCode, raw))
            .OrderBy(h => h.HouseholdCode)
            .Take(limit)
            .Select(h => new GlobalSearchItemDto
            {
                Type = "household",
                Id = h.Id,
                Title = $"Hộ {h.HouseholdCode}",
                Subtitle = "Căn " + h.Apartment!.ApartmentCode + " · Chủ hộ: " +
                           (h.Residents.Where(r => r.IsHouseholdHead).Select(r => r.FullName).FirstOrDefault() ?? "—"),
                Link = "/residents?householdId=" + h.Id
            })
            .ToListAsync());

        results.AddRange(await _context.Residents.AsNoTracking()
            .Where(r => EF.Functions.ILike(r.SearchName, plain) ||
                        EF.Functions.ILike(r.IdentityNumber, raw) ||
                        EF.Functions.ILike(r.PhoneNumber, raw))
            .OrderBy(r => r.FullName)
            .Take(limit)
            .Select(r => new GlobalSearchItemDto
            {
                Type = "resident",
                Id = r.Id,
                Title = r.FullName,
                Subtitle = "CCCD " + r.IdentityNumber + " · Căn " + r.Household!.Apartment!.ApartmentCode + " · " + r.Status,
                Link = "/residents?q=" + r.IdentityNumber
            })
            .ToListAsync());

        results.AddRange(await _context.Payments.AsNoTracking()
            .Where(p => EF.Functions.ILike(p.ReceiptNumber, raw))
            .OrderByDescending(p => p.PaymentDate)
            .Take(limit)
            .Select(p => new GlobalSearchItemDto
            {
                Type = "payment",
                Id = p.Id,
                Title = $"Phiếu thu {p.ReceiptNumber}",
                Subtitle = "Căn " + p.Apartment!.ApartmentCode,
                Link = "/payments?q=" + p.ReceiptNumber
            })
            .ToListAsync());

        return Ok(results);
    }

    // ── Tra cứu hộ / cư dân (PBI-005) ────────────────────────

    [HttpGet("households")]
    public async Task<ActionResult<IEnumerable<HouseholdSearchResponseDto>>> SearchHouseholds(
        [FromQuery] string? search,
        [FromQuery] int? apartmentId,
        [FromQuery] bool? isActive,
        [FromQuery] string? building,
        [FromQuery] PageQuery paging)
    {
        var query = _context.Households.AsNoTracking();

        if (apartmentId.HasValue)
            query = query.Where(h => h.ApartmentId == apartmentId.Value);
        if (isActive.HasValue)
            query = query.Where(h => h.IsActive == isActive.Value);
        if (!string.IsNullOrWhiteSpace(building))
            query = query.Where(h => h.Apartment!.Building == building.Trim());
        if (!string.IsNullOrWhiteSpace(search))
        {
            var raw = TextNormalizer.LikePattern(search.Trim());
            var plain = TextNormalizer.LikePattern(TextNormalizer.Normalize(search));
            query = query.Where(h =>
                EF.Functions.ILike(h.HouseholdCode, raw) ||
                (h.Apartment != null && EF.Functions.ILike(h.Apartment.ApartmentCode, raw)) ||
                h.Residents.Any(r =>
                    EF.Functions.ILike(r.SearchName, plain) ||
                    EF.Functions.ILike(r.IdentityNumber, raw) ||
                    EF.Functions.ILike(r.PhoneNumber, raw)));
        }

        var result = query
            .OrderBy(h => h.HouseholdCode)
            .Select(h => new HouseholdSearchResponseDto
            {
                Id = h.Id,
                HouseholdCode = h.HouseholdCode,
                ApartmentId = h.ApartmentId,
                ApartmentCode = h.Apartment == null ? string.Empty : h.Apartment.ApartmentCode,
                Building = h.Apartment == null ? string.Empty : h.Apartment.Building,
                IsActive = h.IsActive,
                ResidentCount = h.Residents.Count,
                Residents = h.Residents
                    .OrderByDescending(r => r.IsHouseholdHead)
                    .ThenBy(r => r.FullName)
                    .Select(r => new ResidentSearchResponseDto
                    {
                        Id = r.Id,
                        FullName = r.FullName,
                        IdentityNumber = r.IdentityNumber,
                        PhoneNumber = r.PhoneNumber,
                        Relationship = r.Relationship,
                        IsHouseholdHead = r.IsHouseholdHead,
                        Status = r.Status
                    })
                    .ToList()
            });

        return Ok(await result.ToPagedListAsync(Response, paging));
    }

    // ── Tra cứu khoản thu / hóa đơn (PBI-016, 017) ───────────

    [HttpGet("charges")]
    public async Task<ActionResult<IEnumerable<FinancialSearchResponseDto>>> SearchCharges(
        [FromQuery] int? apartmentId,
        [FromQuery] int? feeCollectionId,
        [FromQuery] int? feeCategoryId,
        [FromQuery] string? status,
        [FromQuery] int? month,
        [FromQuery] int? year,
        [FromQuery] bool? overdue,
        [FromQuery] string? q,
        [FromQuery] PageQuery paging)
    {
        var query = _context.FeeCharges.AsNoTracking();
        if (apartmentId.HasValue)
            query = query.Where(c => c.ApartmentId == apartmentId.Value);
        if (feeCollectionId.HasValue)
            query = query.Where(c => c.FeeCollectionId == feeCollectionId.Value);
        if (feeCategoryId.HasValue)
            query = query.Where(c => c.FeeCategoryId == feeCategoryId.Value);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(c => c.Status == status.Trim());
        if (month.HasValue)
            query = query.Where(c => c.FeeCollection!.Month == month.Value);
        if (year.HasValue)
            query = query.Where(c => c.FeeCollection!.Year == year.Value);
        if (overdue == true)
        {
            var today = VnClock.Today;
            query = query.Where(c => c.Amount > c.PaidAmount && c.DueDate != null && c.DueDate < today);
        }
        if (!string.IsNullOrWhiteSpace(q))
            query = query.Where(c => EF.Functions.ILike(c.Apartment!.ApartmentCode, TextNormalizer.LikePattern(q.Trim())));

        var result = query
            .OrderBy(c => c.Apartment!.ApartmentCode)
            .ThenByDescending(c => c.FeeCollection!.Year)
            .ThenByDescending(c => c.FeeCollection!.Month)
            .Select(c => new FinancialSearchResponseDto
            {
                FeeChargeId = c.Id,
                ApartmentId = c.ApartmentId,
                ApartmentCode = c.Apartment == null ? string.Empty : c.Apartment.ApartmentCode,
                FeeCollectionId = c.FeeCollectionId,
                FeeCollectionName = c.FeeCollection == null ? string.Empty : c.FeeCollection.Name,
                FeeCollectionMonth = c.FeeCollection == null ? 0 : c.FeeCollection.Month,
                FeeCollectionYear = c.FeeCollection == null ? 0 : c.FeeCollection.Year,
                FeeCategoryId = c.FeeCategoryId,
                FeeCategoryName = c.FeeCategory == null ? string.Empty : c.FeeCategory.Name,
                TotalAmount = c.Amount,
                PaidAmount = c.PaidAmount,
                OutstandingAmount = c.Amount - c.PaidAmount,
                Status = c.Status,
                DueDate = c.DueDate
            });

        return Ok(await result.ToPagedListAsync(Response, paging));
    }

    [HttpGet("payments")]
    public async Task<ActionResult<IEnumerable<PaymentSearchResponseDto>>> SearchPayments(
        [FromQuery] int? apartmentId,
        [FromQuery] int? feeCollectionId,
        [FromQuery] int? feeCategoryId,
        [FromQuery] DateTime? fromDate,
        [FromQuery] DateTime? toDate,
        [FromQuery] string? receiptNumber,
        [FromQuery] PageQuery paging)
    {
        var query = _context.PaymentDetails.AsNoTracking();
        if (apartmentId.HasValue)
            query = query.Where(d => d.Payment!.ApartmentId == apartmentId.Value);
        if (feeCollectionId.HasValue)
            query = query.Where(d => d.FeeCharge!.FeeCollectionId == feeCollectionId.Value);
        if (feeCategoryId.HasValue)
            query = query.Where(d => d.FeeCharge!.FeeCategoryId == feeCategoryId.Value);
        if (fromDate.HasValue)
        {
            var fromUtc = VnClock.AsDate(fromDate.Value).AddHours(-7);
            query = query.Where(d => d.Payment!.PaymentDate >= fromUtc);
        }
        if (toDate.HasValue)
        {
            var toUtc = VnClock.AsDate(toDate.Value).AddDays(1).AddHours(-7);
            query = query.Where(d => d.Payment!.PaymentDate < toUtc);
        }
        if (!string.IsNullOrWhiteSpace(receiptNumber))
            query = query.Where(d => EF.Functions.ILike(d.Payment!.ReceiptNumber, TextNormalizer.LikePattern(receiptNumber.Trim())));

        var result = query
            .OrderByDescending(d => d.Payment!.PaymentDate)
            .ThenByDescending(d => d.PaymentId)
            .Select(d => new PaymentSearchResponseDto
            {
                PaymentId = d.PaymentId,
                ApartmentId = d.Payment == null ? 0 : d.Payment.ApartmentId,
                ApartmentCode = d.Payment == null || d.Payment.Apartment == null ? string.Empty : d.Payment.Apartment.ApartmentCode,
                ReceiptNumber = d.Payment == null ? string.Empty : d.Payment.ReceiptNumber,
                PaymentDate = d.Payment == null ? default : d.Payment.PaymentDate,
                Amount = d.Amount,
                PaymentMethod = d.Payment == null ? string.Empty : d.Payment.PaymentMethod,
                FeeChargeId = d.FeeChargeId,
                FeeCategoryName = d.FeeCharge == null || d.FeeCharge.FeeCategory == null ? string.Empty : d.FeeCharge.FeeCategory.Name,
                FeeCollectionId = d.FeeCharge == null ? 0 : d.FeeCharge.FeeCollectionId,
                FeeCollectionName = d.FeeCharge == null || d.FeeCharge.FeeCollection == null ? string.Empty : d.FeeCharge.FeeCollection.Name
            });

        return Ok(await result.ToPagedListAsync(Response, paging));
    }
}
