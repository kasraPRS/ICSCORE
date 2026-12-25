namespace UserApi.Core.Models.DTOs;

public sealed record DependencyHealthDto(
    string Name,
    string Status,
    string? Detail = null);

public sealed record ServiceHealthResponseDto(
    string Status,
    DateTime CheckedAtUtc,
    IReadOnlyList<DependencyHealthDto> Dependencies);
