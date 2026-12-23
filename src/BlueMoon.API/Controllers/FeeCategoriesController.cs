using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlueMoon.API.Controllers;

/// <summary>Danh mục khoản thu — Ban quản trị và Kế toán (US-006).</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/[controller]")]
public sealed class FeeCategoriesController(FeeCategoryService categories) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<FeeCategoryResponseDto>>> GetAll([FromQuery] bool? isActive, [FromQuery] string? name) =>
        Ok(await categories.ListAsync(isActive, name));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<FeeCategoryResponseDto>> GetById(int id) => Ok(await categories.GetAsync(id));

    [HttpPost]
    public async Task<ActionResult<FeeCategoryResponseDto>> Create(FeeCategoryCreateDto dto)
    {
        var category = await categories.CreateAsync(dto, User.ToActor());
        return CreatedAtAction(nameof(GetById), new { id = category.Id }, category);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, FeeCategoryUpdateDto dto)
    {
        await categories.UpdateAsync(id, dto, User.ToActor());
        return NoContent();
    }

    [HttpPatch("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        await categories.DeactivateAsync(id, User.ToActor());
        return NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await categories.DeleteAsync(id, User.ToActor());
        return NoContent();
    }
}
