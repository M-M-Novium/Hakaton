using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TapNi.Api.Infrastructure.Persistence;

/// <summary>Enum u bazi kao tekst malim slovima (npr. <c>clerk</c>, <c>waiting</c>), kao u TAPNI_SPEC.md 5.2.</summary>
internal static class EnumValues
{
    public static ValueConverter<TEnum, string> Converter<TEnum>()
        where TEnum : struct, Enum => new(value => ToValue(value), value => Parse<TEnum>(value));

    public static string ToValue<TEnum>(TEnum value)
        where TEnum : struct, Enum => value.ToString().ToLowerInvariant();

    public static TEnum Parse<TEnum>(string value)
        where TEnum : struct, Enum => Enum.Parse<TEnum>(value, ignoreCase: true);
}
