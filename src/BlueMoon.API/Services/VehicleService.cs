using BlueMoon.API.Data;
using BlueMoon.API.DTOs;
using BlueMoon.API.Infrastructure;
using BlueMoon.API.Models;
using Microsoft.EntityFrameworkCore;

namespace BlueMoon.API.Services;

/// <summary>Xe gửi trong chung cư: cơ sở để tính phí gửi xe hằng tháng.</summary>
public sealed class VehicleService(AppDbContext context)
{
    public IQueryable<VehicleResponseDto> Search(VehicleFilter filter)
    {
        var query = context.Vehicles.AsNoTracking();
        if (filter.ApartmentId.HasValue)
            query = query.Where(v => v.ApartmentId == filter.ApartmentId);
        if (!string.IsNullOrWhiteSpace(filter.VehicleType))
            query = query.Where(v => v.VehicleType == filter.VehicleType);
        if (!string.IsNullOrWhiteSpace(filter.Building))
            query = query.Where(v => v.Apartment!.Building == filter.Building.Trim());
        var today = VnClock.Today;
        if (filter.Active == true)
            query = query.Where(v => v.EndDate == null || v.EndDate >= today);
        if (filter.Active == false)
            query = query.Where(v => v.EndDate < today);
        if (!string.IsNullOrWhiteSpace(filter.Q))
        {
            var code = TextNormalizer.LikePattern(filter.Q.Trim());
            var plate = "%" + NormalizePlate(filter.Q) + "%";
            query = query.Where(v => EF.Functions.ILike(v.Apartment!.ApartmentCode, code) ||
                                     (plate != "%%" && EF.Functions.Like(v.LicensePlate, plate)));
        }
        return Project(query);
    }

    public async Task<VehicleResponseDto> GetAsync(int id) =>
        await Project(context.Vehicles.AsNoTracking().Where(v => v.Id == id)).FirstOrDefaultAsync()
        ?? throw BusinessException.NotFound("Không tìm thấy xe.");

    public async Task<VehicleResponseDto> CreateAsync(VehicleInputDto dto)
    {
        var vehicle = new Vehicle();
        await ApplyAsync(vehicle, dto);
        context.Vehicles.Add(vehicle);
        await context.SaveChangesAsync();
        return await GetAsync(vehicle.Id);
    }

    public async Task UpdateAsync(int id, VehicleInputDto dto)
    {
        await ApplyAsync(await FindAsync(id), dto);
        await context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        context.Vehicles.Remove(await FindAsync(id));
        await context.SaveChangesAsync();
    }

    private async Task<Vehicle> FindAsync(int id) =>
        await context.Vehicles.FirstOrDefaultAsync(v => v.Id == id) ?? throw BusinessException.NotFound("Không tìm thấy xe.");

    private async Task ApplyAsync(Vehicle vehicle, VehicleInputDto dto)
    {
        var plate = NormalizePlate(dto.LicensePlate);
        var start = VnClock.AsDate(dto.StartDate!.Value);
        DateTime? end = dto.EndDate.HasValue ? VnClock.AsDate(dto.EndDate.Value) : null;

        if (plate.Length < 4)
            throw BusinessException.Invalid("Biển số phải có ít nhất 4 chữ cái hoặc chữ số.");
        if (end < start)
            throw BusinessException.Invalid("Ngày ngừng gửi không được trước ngày bắt đầu.");
        if (!await context.Apartments.AnyAsync(a => a.Id == dto.ApartmentId))
            throw BusinessException.NotFound("Không tìm thấy căn hộ.");
        if (dto.ResidentId.HasValue && !await context.Residents.AnyAsync(r =>
                r.Id == dto.ResidentId && r.Household!.ApartmentId == dto.ApartmentId))
            throw BusinessException.Invalid("Chủ xe không thuộc căn hộ đã chọn.");
        // Hai lượt gửi của cùng biển số không được giao nhau về thời gian
        if (await context.Vehicles.AnyAsync(v => v.Id != vehicle.Id && v.LicensePlate == plate &&
                (end == null || v.StartDate <= end) && (v.EndDate == null || v.EndDate >= start)))
            throw BusinessException.Conflict($"Biển số {plate} đã được đăng ký gửi trong thời gian này.");

        vehicle.ApartmentId = dto.ApartmentId;
        vehicle.ResidentId = dto.ResidentId;
        vehicle.VehicleType = dto.VehicleType;
        vehicle.LicensePlate = plate;
        vehicle.StartDate = start;
        vehicle.EndDate = end;
    }

    /// <summary>"30a-123.45" → "30A12345", để cùng một biển số không bị nhập thành hai xe.</summary>
    public static string NormalizePlate(string value) =>
        new(value.ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    private static IQueryable<VehicleResponseDto> Project(IQueryable<Vehicle> query) =>
        query.Select(v => new VehicleResponseDto
        {
            Id = v.Id,
            ApartmentId = v.ApartmentId,
            ApartmentCode = v.Apartment!.ApartmentCode,
            Building = v.Apartment.Building,
            ResidentId = v.ResidentId,
            ResidentFullName = v.Resident == null ? null : v.Resident.FullName,
            VehicleType = v.VehicleType,
            LicensePlate = v.LicensePlate,
            StartDate = v.StartDate,
            EndDate = v.EndDate
        });
}
