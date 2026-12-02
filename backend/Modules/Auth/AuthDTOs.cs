namespace TecNM.Api.Modules.Auth;

/// <summary>
/// Request payload sent by the frontend when exchanging a federated token from TecNM_LoginControl.
/// </summary>
public sealed record FederatedTokenRequest(string? Token);

/// <summary>
/// Server-to-server handshake payload sent by TecNM_LoginControl using X-Api-Key.
/// </summary>
public sealed record FederatedHandshakeRequest(
    string? Username,
    string? Name,
    string? Email,
    string? Role);

/// <summary>
/// Response returned to TecNM_LoginControl after issuing a federated session.
/// </summary>
public sealed record FederatedHandshakeResponse(
    string Token,
    string RedirectUrl,
    DateTimeOffset ExpiresAt,
    UserResponse User);

/// <summary>
/// Public federation metadata consumed by the frontend router (never exposes API keys).
/// </summary>
public sealed record AuthConfigResponse(
    bool FederatedOnly,
    string RemoteLoginUrl,
    string DashboardPath);

public sealed record UserResponse(
    Guid Id,
    string Username,
    string Email,
    string Name,
    string Role);

public sealed record AuthSession(
    UserResponse User,
    string Token,
    DateTimeOffset ExpiresAt);
