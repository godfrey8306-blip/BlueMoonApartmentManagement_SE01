namespace BlueMoon.API.DTOs;

public sealed class LookupItemDto
{
    public int Id { get; init; }
    public string Label { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int? ApartmentId { get; init; }
    public int? HouseholdId { get; init; }
}

public sealed class GlobalSearchItemDto
{
    /// <summary>apartment | household | resident | payment</summary>
    public string Type { get; init; } = string.Empty;
    public int Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Subtitle { get; init; }
    public string Link { get; init; } = string.Empty;
}
