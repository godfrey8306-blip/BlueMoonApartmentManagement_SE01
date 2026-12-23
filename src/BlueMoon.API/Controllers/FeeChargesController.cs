using System.Globalization;
using System.Linq.Expressions;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Controllers;

/// <summary>Khoản phải thu &amp; công nợ (PBI-011, 014, 015 / US-009). Ban quản trị và Kế toán.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/fee-charges")]
public sealed class FeeChargesController(FeeChargeService charges) : ControllerBase
{
    private static readonly Dictionary<string, Expression<Func<FeeChargeResponseDto, object?>>> SortColumns = new()
    {
        ["apartment"] = c => c.ApartmentCode,
        ["building"] = c => c.ApartmentBuilding,
        ["collection"] = c => c.FeeCollectionYear * 100 + c.FeeCollectionMonth,
        ["category"] = c => c.FeeCategoryName,
        ["total"] = c => c.TotalAmount,
        ["paid"] = c => c.PaidAmount,
        ["outstanding"] = c => c.OutstandingAmount,
        ["due"] = c => c.DueDate,
        ["status"] = c => c.Status,
    };

    /// <summary>Header X-Total-Count + X-Total-Amount / X-Paid-Amount / X-Outstanding-Amount: tổng của toàn bộ tập lọc.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FeeChargeResponseDto>>> GetAll([FromQuery] FeeChargeFilter filter, [FromQuery] PageQuery paging)
    {
        var query = charges.Search(filter);
        if (paging.Page.HasValue)
        {
            var totals = await query.GroupBy(_ => 1)
                .Select(g => new { Total = g.Sum(c => c.Amount), Paid = g.Sum(c => c.PaidAmount) })
                .FirstOrDefaultAsync();
            SetAmountHeader("X-Total-Amount", totals?.Total ?? 0m);
            SetAmountHeader("X-Paid-Amount", totals?.Paid ?? 0m);
            SetAmountHeader("X-Outstanding-Amount", (totals?.Total ?? 0m) - (totals?.Paid ?? 0m));
        }

        return Ok(await FeeChargeService.Project(query)
            .ApplySort(paging, SortColumns, x => x
                .OrderBy(c => c.ApartmentCode)
                .ThenByDescending(c => c.FeeCollectionYear)
                .ThenByDescending(c => c.FeeCollectionMonth)
                .ThenBy(c => c.FeeCategoryName)
                .ThenBy(c => c.Id))
            .ToPagedListAsync(Response, paging));
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FeeChargeResponseDto>> GetById(int id) => Ok(await charges.GetAsync(id));

    [HttpGet("apartment/{apartmentId:int}")]
    public async Task<ActionResult<FeeChargeDebtSummaryDto>> GetByApartment(
        int apartmentId, [FromQuery] int? feeCollectionId, [FromQuery] string? status) =>
        Ok(await charges.DebtOfApartmentAsync(apartmentId, feeCollectionId, status));

    [HttpGet("debt-summary")]
    public Task<ActionResult<FeeChargeDebtSummaryDto>> GetDebtSummary(
        [FromQuery] int apartmentId, [FromQuery] int? feeCollectionId, [FromQuery] string? status) =>
        GetByApartment(apartmentId, feeCollectionId, status);

    [HttpGet("collection/{collectionId:int}")]
    public Task<ActionResult<IEnumerable<FeeChargeResponseDto>>> GetByCollection(
        int collectionId, [FromQuery] int? apartmentId, [FromQuery] string? status) =>
        GetAll(new FeeChargeFilter { FeeCollectionId = collectionId, ApartmentId = apartmentId, Status = status }, new PageQuery());

    [HttpPost]
    public async Task<ActionResult<FeeChargeResponseDto>> Create(FeeChargeCreateDto dto)
    {
        var charge = await charges.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = charge.Id }, charge);
    }

    [HttpPost("generate")]
    public async Task<ActionResult<FeeChargeGenerateResultDto>> Generate(FeeChargeGenerateDto dto) =>
        Ok(await charges.GenerateAsync(dto, User.ToActor()));

    [HttpPost("provider-bills")]
    public async Task<ActionResult<ProviderBillResultDto>> ImportProviderBills(ProviderBillImportDto dto) =>
        Ok(await charges.ImportProviderBillsAsync(dto, User.ToActor()));

    [HttpPost("reminders")]
    public async Task<ActionResult<IssueResultDto>> SendReminders(ReminderRequestDto dto) =>
        Ok(await charges.SendRemindersAsync(dto, User.ToActor()));

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, FeeChargeUpdateDto dto)
    {
        await charges.UpdateAsync(id, dto);
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await charges.DeleteAsync(id);
        return NoContent();
    }

    private void SetAmountHeader(string name, decimal value) =>
        Response.Headers[name] = value.ToString(CultureInfo.InvariantCulture);
}
