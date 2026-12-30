namespace PrepperApiModels;
public sealed record DeviceSessionTokens(string AccessToken, string RefreshToken, int ExpiresIn, string TokenType = "Bearer");