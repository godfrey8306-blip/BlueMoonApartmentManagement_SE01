using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace BlueMoon.API.Infrastructure;

/// <summary>Lỗi nghiệp vụ do tầng service ném ra; <see cref="ApiExceptionHandler"/> đổi thành HTTP response.</summary>
public sealed class BusinessException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static BusinessException Invalid(string message) => new(StatusCodes.Status400BadRequest, message);
    public static BusinessException Unauthorized(string message) => new(StatusCodes.Status401Unauthorized, message);
    public static BusinessException NotFound(string message) => new(StatusCodes.Status404NotFound, message);
    public static BusinessException Conflict(string message) => new(StatusCodes.Status409Conflict, message);
}

/// <summary>
/// Nơi duy nhất đổi exception thành <c>{ "message": "…" }</c>. Lỗi ràng buộc của PostgreSQL (SQLSTATE 23xxx) → 409;
/// các lỗi khác không xử lý ở đây để vẫn trả 500 và được ghi log.
/// </summary>
public sealed class ApiExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var (status, message) = exception switch
        {
            BusinessException e => (e.StatusCode, e.Message),
            DbUpdateException { InnerException: PostgresException { ConstraintName: { } name } } when UniqueRules.Messages.TryGetValue(name, out var rule) =>
                (StatusCodes.Status409Conflict, rule),
            DbUpdateException { InnerException: PostgresException { SqlState: ['2', '3', ..] } } =>
                (StatusCodes.Status409Conflict, "Dữ liệu bị trùng hoặc đang được sử dụng ở nơi khác. Vui lòng tải lại và thử lại."),
            _ => (0, string.Empty)
        };
        if (status == 0)
            return false;

        context.Response.StatusCode = status;
        await context.Response.WriteAsJsonAsync(new { message }, cancellationToken);
        return true;
    }
}
