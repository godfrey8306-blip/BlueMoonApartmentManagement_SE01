using System.Globalization;
using System.Linq.Expressions;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Controllers;

/// <summary>Ghi nhận thanh toán (PBI-013 / US-008), tra cứu hóa đơn (US-010). Ban quản trị và Kế toán.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/payments")]
public sealed class PaymentsController(PaymentService payments) : ControllerBase
{
    private static readonly Dictionary<string, Expression<Func<PaymentResponseDto, object?>>> SortColumns = new()
    {
        ["date"] = p => p.PaymentDate,
        ["receipt"] = p => p.ReceiptNumber,
        ["apartment"] = p => p.ApartmentCode,
        ["amount"] = p => p.TotalAmount,
        ["method"] = p => p.PaymentMethod,
    };

    /// <summary>Header X-Total-Amount = tổng tiền của toàn bộ tập lọc.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PaymentResponseDto>>> GetAll([FromQuery] PaymentFilter filter, [FromQuery] PageQuery paging)
    {
        var query = payments.Search(filter);
        if (paging.Page.HasValue)
        {
            var sum = await query.SumAsync(p => (decimal?)p.TotalAmount) ?? 0m;
            Response.Headers["X-Total-Amount"] = sum.ToString(CultureInfo.InvariantCulture);
        }

        return Ok(await payments.Project(query)
            .ApplySort(paging, SortColumns, x => x.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.Id))
            .ToPagedListAsync(Response, paging));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PaymentResponseDto>> GetById(int id) => Ok(await payments.GetAsync(id));

    [HttpGet("apartment/{apartmentId:int}")]
    public Task<ActionResult<IEnumerable<PaymentResponseDto>>> GetByApartment(int apartmentId) =>
        GetAll(new PaymentFilter { ApartmentId = apartmentId }, new PageQuery());

    [HttpGet("fee-charge/{feeChargeId:int}")]
    public async Task<ActionResult<IEnumerable<PaymentDetailHistoryDto>>> GetByFeeCharge(int feeChargeId) =>
        Ok(await payments.HistoryOfChargeAsync(feeChargeId));

    [HttpGet("next-receipt-number")]
    public async Task<ActionResult<object>> NextReceiptNumber() =>
        Ok(new { receiptNumber = await payments.NextReceiptNumberAsync() });

    [HttpPost]
    public async Task<ActionResult<PaymentResponseDto>> Create(PaymentCreateDto dto)
    {
        var payment = await payments.RecordAsync(dto, User.ToActor());
        return CreatedAtAction(nameof(GetById), new { id = payment.Id }, payment);
    }
}
