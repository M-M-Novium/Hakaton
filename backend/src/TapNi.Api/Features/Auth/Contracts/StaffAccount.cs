namespace TapNi.Api.Features.Auth;

public sealed record StaffAccount(Guid Id, string Username, string DisplayName, string Role, InstitutionInfo Institution, DeskInfo? Desk);
