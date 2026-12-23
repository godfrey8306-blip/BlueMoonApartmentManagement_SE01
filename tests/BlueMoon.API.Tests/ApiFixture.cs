using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using BlueMoon.API;
using BlueMoon.API.Data;
using BlueMoon.API.Models;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace BlueMoon.API.Tests;

/// <summary>
/// Chạy API thật trên một database PostgreSQL riêng cho mỗi lần test (bluemoon_test_xxx).
/// Database do fixture tạo ra và chỉ database đó bị xóa khi chạy xong.
/// Kết nối lấy từ biến BLUEMOON_TEST_CONNECTION; nếu không có thì dùng user-secrets của BlueMoon.API.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly string _databaseName = $"bluemoon_test_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program> _factory = null!;
    private string _connectionString = string.Empty;
    private int _sequence;

    public HttpClient Admin { get; private set; } = null!;
    public HttpClient Accountant { get; private set; } = null!;
    public HttpClient Anonymous { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var baseConnection = Environment.GetEnvironmentVariable("BLUEMOON_TEST_CONNECTION")
            ?? new ConfigurationBuilder().AddUserSecrets<Program>().Build().GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("Hãy đặt BLUEMOON_TEST_CONNECTION hoặc user-secrets ConnectionStrings:DefaultConnection.");
        _connectionString = new NpgsqlConnectionStringBuilder(baseConnection) { Database = _databaseName }.ConnectionString;

        await using (var db = NewDbContext())
        {
            await db.Database.MigrateAsync();
            db.Users.AddRange(
                NewUser("admin_test", Roles.Admin),
                NewUser("ketoan_test", Roles.Accountant));
            await db.SaveChangesAsync();
        }

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", _connectionString);
            builder.UseSetting("Jwt:Secret", "test-only-secret-0123456789-0123456789");
            builder.UseSetting("Logging:LogLevel:Default", "Warning");
        });

        await using var context = NewDbContext();
        Admin = ClientFor(await context.Users.SingleAsync(u => u.Username == "admin_test"));
        Accountant = ClientFor(await context.Users.SingleAsync(u => u.Username == "ketoan_test"));
        Anonymous = NewClient();
    }

    public async Task DisposeAsync()
    {
        await _factory.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var db = NewDbContext();
        await db.Database.EnsureDeletedAsync();
    }

    public AppDbContext NewDbContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_connectionString).Options);

    public HttpClient ClientFor(User user)
    {
        var client = NewClient();
        var token = _factory.Services.GetRequiredService<JwtTokenService>().CreateToken(user).Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private HttpClient NewClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public static User NewUser(string username, string role, int? householdId = null) => new()
    {
        Username = username,
        FullName = username,
        Email = $"{username}@test.local",
        PasswordHash = "not-used",
        Role = role,
        HouseholdId = householdId
    };

    // ── Dữ liệu test: mỗi lần gọi tạo bản ghi mới nên các test không phụ thuộc nhau ──

    public int Next() => Interlocked.Increment(ref _sequence);

    public async Task<Apartment> NewApartment(decimal area = 70m, int residents = 0)
    {
        var n = Next();
        await using var db = NewDbContext();
        var apartment = new Apartment { ApartmentCode = $"T-{n:0000}", Building = "T", Floor = 1, Area = area, Status = "Occupied" };
        var household = new Household { HouseholdCode = $"HK-T{n:0000}", Apartment = apartment };
        for (var i = 0; i < residents; i++)
        {
            household.Residents.Add(new Resident
            {
                FullName = $"Người {n}-{i}",
                IdentityNumber = $"{n:000000}{i:000000}",
                Gender = "Nam",
                Relationship = i == 0 ? "Chủ hộ" : "Con",
                IsHouseholdHead = i == 0
            });
        }
        db.Households.Add(household);
        await db.SaveChangesAsync();
        return apartment;
    }

    /// <summary>Mỗi đợt thu là một tháng riêng (mỗi tháng chỉ được có một đợt).</summary>
    public async Task<(int Id, int Month, int Year)> NewCollection()
    {
        var n = Next();
        int month = n % 12 + 1, year = 2030 + n / 12;
        var id = await PostId(Accountant, "/api/feecollections", new { name = $"Đợt {n}", month, year });
        return (id, month, year);
    }

    public Task<int> NewCategory(decimal price, string method = "Fixed") =>
        PostId(Accountant, "/api/feecategories", new
        {
            code = $"KT{Next():0000}",
            name = $"Khoản {Next()}",
            unit = "đơn vị",
            unitPrice = price,
            calculationMethod = method,
            effectiveFrom = "2026-01-01",
            isMandatory = method != "Voluntary"
        });

    public Task<int> NewVehicle(int apartmentId, string type, string plate, string start, string? end = null) =>
        PostId(Admin, "/api/vehicles", new { apartmentId, vehicleType = type, licensePlate = plate, startDate = start, endDate = end });

    public static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    public static async Task<JsonElement> Post(HttpClient client, string url, object body) =>
        await Json(await client.PostAsJsonAsync(url, body));

    public async Task<int> NewCharge(int apartmentId, decimal amount)
    {
        var collection = await NewCollection();
        var category = await NewCategory(amount);
        return await PostId(Accountant, "/api/fee-charges",
            new { feeCollectionId = collection.Id, apartmentId, feeCategoryId = category, quantity = 1 });
    }

    public Task<HttpResponseMessage> Pay(int apartmentId, int chargeId, decimal amount) =>
        Accountant.PostAsJsonAsync("/api/payments", new
        {
            apartmentId,
            receiptNumber = $"PT-TEST-{Next()}",
            paymentMethod = "Tiền mặt",
            details = new[] { new { feeChargeId = chargeId, amount } }
        });

    public static async Task<int> PostId(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"POST {url} → {(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement.GetProperty("id").GetInt32();
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
