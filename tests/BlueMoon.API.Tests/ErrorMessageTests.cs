using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BlueMoon.API.Tests;

/// <summary>Thông báo lỗi trả về cho người dùng là tiếng Việt.</summary>
[Collection("api")]
public sealed class ErrorMessageTests(ApiFixture api)
{
    [Fact(DisplayName = "TC-ERR-01 Dữ liệu sai → 400, thông báo tiếng Việt")]
    public async Task InvalidInput()
    {
        var response = await api.Admin.PostAsJsonAsync("/api/auth/login", new { username = "", password = "ngan" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal("Trường Username không được để trống.", errors.GetProperty("Username")[0].GetString());
        Assert.Equal("Trường Password phải dài từ 8 đến 200 ký tự.", errors.GetProperty("Password")[0].GetString());
    }

    [Fact(DisplayName = "TC-ERR-02 Không tìm thấy → 404, thông báo tiếng Việt")]
    public async Task NotFound()
    {
        var response = await api.Admin.GetAsync("/api/residents/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Không tìm thấy nhân khẩu.", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").GetString());
    }
}
