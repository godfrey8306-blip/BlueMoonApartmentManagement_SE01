using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Ghi nhận và tra cứu thanh toán (PBI-013, PBI-016, PBI-017).</summary>
public sealed class PaymentService(AppDbContext context, FeeChargeService charges, NotificationService notifications)
{
    public IQueryable<Payment> Search(PaymentFilter filter)
    {
        var query = context.Payments.AsNoTracking();

        if (filter.ApartmentId.HasValue)
            query = query.Where(p => p.ApartmentId == filter.ApartmentId);
        if (filter.FeeChargeId.HasValue)
            query = query.Where(p => p.PaymentDetails.Any(d => d.FeeChargeId == filter.FeeChargeId));
        if (filter.FeeCollectionId.HasValue)
            query = query.Where(p => p.PaymentDetails.Any(d => d.FeeCharge!.FeeCollectionId == filter.FeeCollectionId));
        if (!string.IsNullOrWhiteSpace(filter.ReceiptNumber))
        {
            var receipt = TextNormalizer.LikePattern(filter.ReceiptNumber.Trim());
            query = query.Where(p => EF.Functions.ILike(p.ReceiptNumber, receipt));
        }
        if (!string.IsNullOrWhiteSpace(filter.Method))
            query = query.Where(p => p.PaymentMethod == filter.Method.Trim());
        if (!string.IsNullOrWhiteSpace(filter.Building))
            query = query.Where(p => p.Apartment!.Building == filter.Building.Trim());
        // fromDate/toDate là ngày theo lịch VN → quy về khoảng UTC
        if (filter.FromDate.HasValue)
        {
            var fromUtc = VnClock.AsDate(filter.FromDate.Value).AddHours(-7);
            query = query.Where(p => p.PaymentDate >= fromUtc);
        }
        if (filter.ToDate.HasValue)
        {
            var toUtc = VnClock.AsDate(filter.ToDate.Value).AddDays(1).AddHours(-7);
            query = query.Where(p => p.PaymentDate < toUtc);
        }
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var raw = TextNormalizer.LikePattern(filter.Q.Trim());
            var plain = TextNormalizer.LikePattern(TextNormalizer.Normalize(filter.Q));
            query = query.Where(p =>
                EF.Functions.ILike(p.ReceiptNumber, raw) ||
                EF.Functions.ILike(p.Apartment!.ApartmentCode, raw) ||
                (p.Resident != null && EF.Functions.ILike(p.Resident.SearchName, plain)));
        }

        return query;
    }

    public async Task<PaymentResponseDto> GetAsync(int id) =>
        await Project(context.Payments.AsNoTracking().Where(p => p.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Không tìm thấy phiếu thu.");

    public async Task<List<PaymentDetailHistoryDto>> HistoryOfChargeAsync(int feeChargeId)
    {
        if (!await context.FeeCharges.AnyAsync(c => c.Id == feeChargeId))
            throw BusinessException.NotFound("Fee charge not found.");

        return await context.PaymentDetails.AsNoTracking()
            .Where(d => d.FeeChargeId == feeChargeId)
            .OrderByDescending(d => d.Payment!.PaymentDate)
            .ThenByDescending(d => d.Id)
            .Select(d => new PaymentDetailHistoryDto
            {
                PaymentId = d.PaymentId,
                ReceiptNumber = d.Payment!.ReceiptNumber,
                PaymentDate = d.Payment.PaymentDate,
                PaymentMethod = d.Payment.PaymentMethod,
                Amount = d.Amount
            })
            .ToListAsync();
    }

    /// <summary>Gợi ý mã phiếu thu kế tiếp: PT{yyyyMMdd}-{số thứ tự trong ngày}.</summary>
    public async Task<string> NextReceiptNumberAsync()
    {
        var prefix = $"PT{VnClock.Today:yyyyMMdd}-";
        var count = await context.Payments.CountAsync(p => p.ReceiptNumber.StartsWith(prefix));
        string candidate;
        do
        {
            count++;
            candidate = $"{prefix}{count:0000}";
        } while (await context.Payments.AnyAsync(p => p.ReceiptNumber == candidate));
        return candidate;
    }

    /// <summary>
    /// Thu tiền. Các khoản phải thu bị khóa TRƯỚC khi kiểm tra số nợ, nên hai người thu cùng lúc
    /// sẽ xếp hàng: người sau đọc được số đã thu của người trước và bị từ chối nếu vượt nợ (BUG-01).
    /// </summary>
    public async Task<PaymentResponseDto> RecordAsync(PaymentCreateDto dto, Actor actor)
    {
        if (!await context.Users.AnyAsync(u => u.Id == actor.Id && u.IsActive && (u.Role == Roles.Admin || u.Role == Roles.Accountant)))
            throw BusinessException.Unauthorized("Tài khoản không còn quyền thu tiền.");

        var paymentDate = dto.PaymentDate.HasValue
            ? DateTime.SpecifyKind(dto.PaymentDate.Value, DateTimeKind.Utc)
            : DateTime.UtcNow;
        if (paymentDate > DateTime.UtcNow.AddMinutes(5))
            throw BusinessException.Invalid("Ngày thanh toán không được ở tương lai.");

        var receiptNumber = dto.ReceiptNumber.Trim();
        if (await context.Payments.AnyAsync(p => p.ReceiptNumber == receiptNumber))
            throw BusinessException.Conflict("Receipt number already exists.");

        var apartment = await context.Apartments.FirstOrDefaultAsync(a => a.Id == dto.ApartmentId)
            ?? throw BusinessException.NotFound("Apartment not found.");

        if (dto.ResidentId.HasValue && !await context.Residents.AnyAsync(r =>
                r.Id == dto.ResidentId && r.Household!.ApartmentId == dto.ApartmentId))
            throw BusinessException.Invalid("Resident does not belong to the selected apartment.");

        var amounts = new Dictionary<int, decimal>();
        foreach (var detail in dto.Details)
        {
            if (!amounts.TryAdd(detail.FeeChargeId, Money.Round(detail.Amount)))
                throw BusinessException.Invalid("A fee charge may appear only once in a payment.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        var locked = await charges.LockAsync(amounts.Keys);
        if (locked.Count != amounts.Count)
            throw BusinessException.NotFound("One or more fee charges were not found.");
        if (locked.Any(c => c.ApartmentId != dto.ApartmentId))
            throw BusinessException.Invalid("All fee charges must belong to the selected apartment.");
        if (locked.Any(c => c.FeeCollection!.Status == "Cancelled"))
            throw BusinessException.Conflict("Không thể thu tiền cho khoản thuộc đợt thu đã hủy.");

        var payment = new Payment
        {
            ApartmentId = dto.ApartmentId,
            ResidentId = dto.ResidentId,
            ReceivedByUserId = actor.Id,
            ReceiptNumber = receiptNumber,
            PaymentDate = paymentDate,
            TotalAmount = amounts.Values.Sum(),
            PaymentMethod = dto.PaymentMethod.Trim(),
            Note = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim()
        };
        foreach (var charge in locked)
        {
            charge.ReceivePayment(amounts[charge.Id]);
            payment.PaymentDetails.Add(new PaymentDetail { FeeCharge = charge, Amount = amounts[charge.Id] });
        }
        context.Payments.Add(payment);

        await NotifyAsync(payment, apartment, locked, actor);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();

        return await GetAsync(payment.Id);
    }

    private async Task NotifyAsync(Payment payment, Apartment apartment, List<FeeCharge> paid, Actor actor)
    {
        var day = VnClock.DateOf(payment.PaymentDate);
        var lateCount = paid.Count(c => c.DueDate.HasValue && day > VnClock.AsDate(c.DueDate.Value));
        var items = string.Join(", ", paid.Select(c => $"{c.FeeCategory!.Name} {c.FeeCollection!.Month:00}/{c.FeeCollection.Year}"));

        await notifications.NotifyApartmentAsync(apartment.Id, actor.Id, "PaymentReceived",
            $"Đã nhận thanh toán {payment.TotalAmount:N0} đ",
            $"Phiếu thu {payment.ReceiptNumber} ngày {day:dd/MM/yyyy}: {items}. Cảm ơn quý cư dân!",
            "/portal/payments", "success");
        await notifications.NotifyStaffAsync(actor.Id, "Payment",
            $"Phiếu thu {payment.ReceiptNumber} — căn {apartment.ApartmentCode}",
            $"{actor.Name} đã thu {payment.TotalAmount:N0} đ ({payment.PaymentMethod})" +
            (lateCount > 0 ? $", trong đó {lateCount} khoản nộp trễ hạn." : "."),
            $"/payments?q={Uri.EscapeDataString(payment.ReceiptNumber)}", lateCount > 0 ? "warning" : "success");
    }

    public IQueryable<PaymentResponseDto> Project(IQueryable<Payment> query) =>
        query.Select(p => new PaymentResponseDto
        {
            Id = p.Id,
            ApartmentId = p.ApartmentId,
            ApartmentCode = p.Apartment == null ? string.Empty : p.Apartment.ApartmentCode,
            ResidentId = p.ResidentId,
            ResidentFullName = p.Resident == null ? string.Empty : p.Resident.FullName,
            ReceivedByUserId = p.ReceivedByUserId,
            ReceivedByUsername = context.Users.Where(u => u.Id == p.ReceivedByUserId).Select(u => u.FullName).FirstOrDefault() ?? string.Empty,
            ReceiptNumber = p.ReceiptNumber,
            PaymentDate = p.PaymentDate,
            TotalAmount = p.TotalAmount,
            PaymentMethod = p.PaymentMethod,
            Note = p.Note ?? string.Empty,
            Details = p.PaymentDetails
                .OrderBy(d => d.Id)
                .Select(d => new PaymentDetailResponseDto
                {
                    Id = d.Id,
                    FeeChargeId = d.FeeChargeId,
                    FeeCategoryName = d.FeeCharge!.FeeCategory!.Name,
                    FeeCollectionId = d.FeeCharge.FeeCollectionId,
                    FeeCollectionName = d.FeeCharge.FeeCollection!.Name,
                    Amount = d.Amount,
                    DueDate = d.FeeCharge.DueDate,
                    // Trễ hạn nếu thời điểm nộp (giờ VN) đã sang ngày sau hạn nộp: PaymentDate ≥ DueDate + 1 ngày - 7 giờ
                    IsLate = d.FeeCharge.DueDate != null && p.PaymentDate >= d.FeeCharge.DueDate.Value.AddHours(17)
                })
                .ToList()
        });
}
