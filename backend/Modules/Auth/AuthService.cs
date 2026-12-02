using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TecNM.Api.Data;

namespace TecNM.Api.Modules.Auth;

public sealed record JwtSettings(
    string Issuer,
    string Audience,
    int LifetimeHours,
    SymmetricSecurityKey SigningKey);

public sealed record LoginControlSettings(
    string ApiKey,
    string RemoteLoginUrl,
    string ValidateUrl,
    string DashboardPath);

/// <summary>
/// Federated identity service integrated with TecNM_LoginControl.
/// Local password authentication is disabled per institutional architecture rules.
/// </summary>
public sealed class AuthService(
    TecNMDbContext dbContext,
    JwtSettings jwtSettings,
    LoginControlSettings loginControlSettings,
    IHttpClientFactory httpClientFactory)
{
    public AuthConfigResponse GetPublicConfig() =>
        new(
            FederatedOnly: true,
            RemoteLoginUrl: loginControlSettings.RemoteLoginUrl,
            DashboardPath: loginControlSettings.DashboardPath);

    public bool IsValidApiKey(string? providedKey)
    {
        if (string.IsNullOrWhiteSpace(providedKey) || string.IsNullOrWhiteSpace(loginControlSettings.ApiKey))
        {
            return false;
        }

        var expectedBytes = Encoding.UTF8.GetBytes(loginControlSettings.ApiKey);
        var actualBytes = Encoding.UTF8.GetBytes(providedKey.Trim());
        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }

    /// <summary>
    /// Validates an incoming token from TecNM_LoginControl either against the remote
    /// ValidateUrl endpoint or by verifying a shared HMAC-SHA256 JWT signature,
    /// then issues an internal session cookie for TecNM_Incomes.
    /// </summary>
    public async Task<AuthSession?> ExchangeFederatedTokenAsync(
        string? rawToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var token = rawToken.Trim();
        FederatedClaims? remoteClaims = null;

        // 1. If a remote validation URL is configured, verify session state with TecNM_LoginControl
        if (!string.IsNullOrWhiteSpace(loginControlSettings.ValidateUrl))
        {
            remoteClaims = await ValidateAgainstRemoteAsync(token, cancellationToken);
        }

        // 2. Otherwise verify JWT signed with the shared API Key or local Jwt:SecretKey
        remoteClaims ??= ValidateFederatedJwt(token);

        if (remoteClaims is null)
        {
            return null;
        }

        return await BuildSessionAsync(
            remoteClaims.Username,
            remoteClaims.Name,
            remoteClaims.Email,
            remoteClaims.Role,
            cancellationToken);
    }

    /// <summary>
    /// Server-to-server handshake used when TecNM_LoginControl posts authenticated user info
    /// with X-Api-Key and redirects the browser to /dashboard?token=...
    /// </summary>
    public async Task<AuthSession?> CreateHandshakeSessionAsync(
        FederatedHandshakeRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username))
        {
            return null;
        }

        return await BuildSessionAsync(
            request.Username.Trim(),
            request.Name?.Trim(),
            request.Email?.Trim(),
            request.Role?.Trim(),
            cancellationToken);
    }

    public UserResponse? GetCurrentUser(ClaimsPrincipal principal)
    {
        var idValue = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        var username = principal.FindFirst("username")?.Value;
        var email = principal.FindFirst(JwtRegisteredClaimNames.Email)?.Value;
        var name = principal.FindFirst(JwtRegisteredClaimNames.Name)?.Value;
        var role = principal.FindFirst("role")?.Value;

        if (!Guid.TryParse(idValue, out var id)
            || string.IsNullOrWhiteSpace(username)
            || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(name)
            || string.IsNullOrWhiteSpace(role))
        {
            return null;
        }

        return new UserResponse(id, username, email, name, role);
    }

    private async Task<FederatedClaims?> ValidateAgainstRemoteAsync(
        string token,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = httpClientFactory.CreateClient("LoginControl");
            using var message = new HttpRequestMessage(HttpMethod.Post, loginControlSettings.ValidateUrl);
            message.Headers.TryAddWithoutValidation("X-Api-Key", loginControlSettings.ApiKey);
            message.Content = JsonContent.Create(new { token });

            using var response = await client.SendAsync(message, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            var payload = await response.Content.ReadFromJsonAsync<RemoteValidatePayload>(cancellationToken);
            if (payload is null || payload.Valid == false || string.IsNullOrWhiteSpace(payload.Username))
            {
                return null;
            }

            return new FederatedClaims(
                payload.Username.Trim(),
                payload.Name?.Trim(),
                payload.Email?.Trim(),
                payload.Role?.Trim());
        }
        catch
        {
            return null;
        }
    }

    private FederatedClaims? ValidateFederatedJwt(string token)
    {
        var candidateKeys = new List<SecurityKey> { jwtSettings.SigningKey };
        if (!string.IsNullOrWhiteSpace(loginControlSettings.ApiKey)
            && Encoding.UTF8.GetByteCount(loginControlSettings.ApiKey) >= 32)
        {
            candidateKeys.Add(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(loginControlSettings.ApiKey)));
        }

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        foreach (var key in candidateKeys)
        {
            try
            {
                var principal = handler.ValidateToken(
                    token,
                    new TokenValidationParameters
                    {
                        ValidateIssuer = false,
                        ValidateAudience = false,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = key,
                        ValidateLifetime = true,
                        RequireExpirationTime = false,
                        ClockSkew = TimeSpan.FromMinutes(2)
                    },
                    out _);

                var username = principal.FindFirst("username")?.Value
                    ?? principal.FindFirst("sub")?.Value
                    ?? principal.FindFirst("unique_name")?.Value
                    ?? principal.FindFirst(ClaimTypes.Name)?.Value;

                if (string.IsNullOrWhiteSpace(username))
                {
                    continue;
                }

                var name = principal.FindFirst("name")?.Value
                    ?? principal.FindFirst("fullName")?.Value
                    ?? username;
                var email = principal.FindFirst("email")?.Value
                    ?? $"{username}@tecnm.mx";
                var role = principal.FindFirst("role")?.Value
                    ?? principal.FindFirst(ClaimTypes.Role)?.Value
                    ?? "Cajero";

                return new FederatedClaims(username, name, email, role);
            }
            catch
            {
                // Try next key
            }
        }

        return null;
    }

    private async Task<AuthSession> BuildSessionAsync(
        string username,
        string? name,
        string? email,
        string? role,
        CancellationToken cancellationToken)
    {
        var dbUser = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Username == username, cancellationToken);

        var resolvedId = dbUser?.Id ?? Guid.NewGuid();
        var resolvedName = !string.IsNullOrWhiteSpace(name) ? name : (dbUser?.Name ?? username);
        var resolvedEmail = !string.IsNullOrWhiteSpace(email) ? email : (dbUser?.Email ?? $"{username}@tecnm.mx");
        var resolvedRole = NormalizeRole(!string.IsNullOrWhiteSpace(role) ? role : (dbUser?.Role ?? "Cajero"));

        var userResponse = new UserResponse(resolvedId, username, resolvedEmail, resolvedName, resolvedRole);
        var expiresAt = DateTimeOffset.UtcNow.AddHours(jwtSettings.LifetimeHours);

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userResponse.Id.ToString()),
            new Claim("username", userResponse.Username),
            new Claim(JwtRegisteredClaimNames.Email, userResponse.Email),
            new Claim(JwtRegisteredClaimNames.Name, userResponse.Name),
            new Claim("name", userResponse.Username),
            new Claim("fullName", userResponse.Name),
            new Claim("role", userResponse.Role)
        };

        var jwt = new JwtSecurityToken(
            issuer: jwtSettings.Issuer,
            audience: jwtSettings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt.UtcDateTime,
            signingCredentials: new SigningCredentials(jwtSettings.SigningKey, SecurityAlgorithms.HmacSha256));

        return new AuthSession(userResponse, new JwtSecurityTokenHandler().WriteToken(jwt), expiresAt);
    }

    private static string NormalizeRole(string? role) =>
        role?.Trim() switch
        {
            "Admin" or "ADMIN" or "Administrador" => "Admin",
            "Auditor" or "AUDITOR" => "Auditor",
            "User" or "USER" => "User",
            _ => "Cajero"
        };

    private sealed record FederatedClaims(string Username, string? Name, string? Email, string? Role);
    private sealed record RemoteValidatePayload(bool? Valid, string? Username, string? Name, string? Email, string? Role);
}
