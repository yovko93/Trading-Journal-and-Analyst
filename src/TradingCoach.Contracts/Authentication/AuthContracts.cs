namespace TradingCoach.Contracts.Authentication;

public sealed record CurrentUserResponse(Guid Id, string Email);

public sealed record IdentityRegisterRequest(string Email, string Password);

public sealed record IdentityLoginRequest(string Email, string Password);

public sealed record IdentityRefreshRequest(string RefreshToken);

public sealed record IdentityAccessTokenResponse(
    string TokenType,
    string AccessToken,
    long ExpiresIn,
    string RefreshToken);
