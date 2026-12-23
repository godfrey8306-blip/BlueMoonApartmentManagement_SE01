using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BlueMoon.API.Controllers;

/// <summary>Đợt quyên góp (US-007). Ban quản trị mở đợt; Ban quản trị và Kế toán ghi nhận đóng góp.</summary>
[ApiController]
[Authorize(Roles = Roles.Staff)]
[Route("api/donation-campaigns")]
public sealed class DonationCampaignsController(DonationService donations) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IEnumerable<DonationCampaignDto>>> GetAll() => Ok(await donations.ListAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<DonationCampaignDto>> GetById(int id) => Ok(await donations.GetAsync(id));

    [Authorize(Roles = Roles.Admin)]
    [HttpPost]
    public async Task<ActionResult<DonationCampaignDto>> Create(DonationCampaignInputDto dto)
    {
        var campaign = await donations.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = campaign.Id }, campaign);
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, DonationCampaignInputDto dto)
    {
        await donations.UpdateAsync(id, dto);
        return NoContent();
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await donations.DeleteAsync(id);
        return NoContent();
    }

    [HttpGet("{id:int}/donations")]
    public async Task<ActionResult<IEnumerable<DonationDto>>> GetDonations(int id) => Ok(await donations.DonationsAsync(id));

    [HttpPost("{id:int}/donations")]
    public async Task<IActionResult> Donate(int id, DonationInputDto dto)
    {
        await donations.DonateAsync(id, dto, User.ToActor());
        return NoContent();
    }
}
