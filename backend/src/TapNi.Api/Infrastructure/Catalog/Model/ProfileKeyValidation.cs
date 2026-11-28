namespace TapNi.Api.Infrastructure.Catalog;

public sealed record ProfileKeyValidation(
    string? Pattern, int? MinLength, int? MaxLength, decimal? Min, decimal? Max, string? Message);
