namespace TapNi.Api.Features.Auth;

public sealed record LoginResponse(string AccessToken, string TokenType, DateTimeOffset ExpiresAt, StaffAccount User);
