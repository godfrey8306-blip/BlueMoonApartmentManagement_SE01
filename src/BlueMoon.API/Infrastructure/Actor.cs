using System.Security.Claims;

namespace BlueMoon.API.Infrastructure;

/// <summary>Người đang thực hiện thao tác. Controller lấy từ JWT rồi truyền xuống service.</summary>
public sealed record Actor(int Id, string Name);

public static class ActorExtensions
{
    public static Actor ToActor(this ClaimsPrincipal user) =>
        new(user.GetUserId() ?? throw BusinessException.Unauthorized("Phiên đăng nhập không hợp lệ."),
            user.Identity?.Name ?? string.Empty);
}
