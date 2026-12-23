using System.Linq.Expressions;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlueMoon.API.Controllers;

/// <summary>Xe gửi trong chung cư. Kế toán chỉ xem; Ban quản trị đăng ký, sửa, ngừng gửi.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/vehicles")]
public sealed class VehiclesController(VehicleService vehicles) : ControllerBase
{
    private static readonly Dictionary<string, Expression<Func<VehicleResponseDto, object?>>> SortColumns = new()
    {
        ["apartment"] = v => v.ApartmentCode,
        ["plate"] = v => v.LicensePlate,
        ["type"] = v => v.VehicleType,
        ["start"] = v => v.StartDate,
    };

    [HttpGet]
    public async Task<ActionResult<IEnumerable<VehicleResponseDto>>> GetAll([FromQuery] VehicleFilter filter, [FromQuery] PageQuery paging) =>
        Ok(await vehicles.Search(filter)
            .ApplySort(paging, SortColumns, x => x.OrderBy(v => v.ApartmentCode).ThenBy(v => v.LicensePlate).ThenBy(v => v.Id))
            .ToPagedListAsync(Response, paging));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VehicleResponseDto>> GetById(int id) => Ok(await vehicles.GetAsync(id));

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<VehicleResponseDto>> Create(VehicleInputDto dto)
    {
        var vehicle = await vehicles.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = vehicle.Id }, vehicle);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, VehicleInputDto dto)
    {
        await vehicles.UpdateAsync(id, dto);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await vehicles.DeleteAsync(id);
        return NoContent();
    }
}
