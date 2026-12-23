using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlueMoon.API.Controllers;

/// <summary>Đợt thu theo kỳ (US-006) + phát hành giấy báo phí (PBI-012). Ban quản trị và Kế toán.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/[controller]")]
public sealed class FeeCollectionsController(FeeCollectionService collections) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FeeCollectionResponseDto>>> GetAll(
        [FromQuery] int? month, [FromQuery] int? year, [FromQuery] string? status) =>
        Ok(await collections.ListAsync(month, year, status));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FeeCollectionResponseDto>> GetById(int id) => Ok(await collections.GetAsync(id));

    [HttpPost]
    public async Task<ActionResult<FeeCollectionResponseDto>> Create(FeeCollectionCreateDto dto)
    {
        var collection = await collections.CreateAsync(dto, User.ToActor());
        return CreatedAtAction(nameof(GetById), new { id = collection.Id }, collection);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, FeeCollectionUpdateDto dto)
    {
        await collections.UpdateAsync(id, dto, User.ToActor());
        return NoContent();
    }

    [HttpPatch("{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, FeeCollectionStatusDto dto)
    {
        await collections.UpdateStatusAsync(id, dto.Status, User.ToActor());
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await collections.DeleteAsync(id, User.ToActor());
        return NoContent();
    }

    [HttpPost("{id:int}/notices")]
    public async Task<ActionResult<IssueResultDto>> IssueNotices(int id, IssueNoticesRequestDto? dto) =>
        Ok(await collections.IssueNoticesAsync(id, dto, User.ToActor()));

    /// <summary>Danh sách giấy báo (kèm chi tiết từng khoản) để xem / in.</summary>
    [HttpGet("{id:int}/notices")]
    public async Task<ActionResult<IEnumerable<FeeNoticeDto>>> GetNotices(
        int id, [FromQuery] string? type, [FromQuery] string? building, [FromQuery] string? q) =>
        Ok(await collections.NoticesAsync(id, type, building, q));
}
