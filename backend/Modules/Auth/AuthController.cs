using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TecNM.Api.Modules.Auth;

/// <summary>
/// Federated identity controller. Local password login is disabled;
/// authentication is delegated to TecNM_LoginControl.
/// </summary>
[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    AuthService authService,
    LoginControlSettings loginControlSettings) : ControllerBase
{
    /// <summary>
    /// Returns public federated login configuration for the frontend router.
    /// </summary>
    [AllowAnonymous]
    [HttpGet("config")]
    public ActionResult<AuthConfigResponse> GetConfig()
        => Ok(authService.GetPublicConfig());

    /// <summary>
    /// Exchanges a federated token issued by TecNM_LoginControl for an HttpOnly session cookie.
    /// </summary>
    [AllowAnonymous]
    [HttpPost("federated/exchange")]
    public async Task<ActionResult<UserResponse>> ExchangeFederatedToken(
        [FromBody] FederatedTokenRequest? request,
        CancellationToken cancellationToken)
    {
        var session = await authService.ExchangeFederatedTokenAsync(request?.Token, cancellationToken);
        if (session is null)
        {
            return Unauthorized(new { message = "Token federado inválido o expirado. Inicia sesión en TecNM_LoginControl." });
        }

        AppendSessionCookies(session);
        return Ok(session.User);
    }

    /// <summary>
    /// Server-to-server handshake endpoint for TecNM_LoginControl authenticated with X-Api-Key.
    /// Returns a signed token and the target Dashboard path (/dashboard).
    /// </summary>
    [AllowAnonymous]
    [HttpPost("federated/handshake")]
    public async Task<ActionResult<FederatedHandshakeResponse>> FederatedHandshake(
        [FromHeader(Name = "X-Api-Key")] string? apiKey,
        [FromBody] FederatedHandshakeRequest? request,
        CancellationToken cancellationToken)
    {
        if (!authService.IsValidApiKey(apiKey))
        {
            return Unauthorized(new { message = "API Key inválida." });
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Username))
        {
            return BadRequest(new { message = "Se requiere el campo username." });
        }

        var session = await authService.CreateHandshakeSessionAsync(request, cancellationToken);
        if (session is null)
        {
            return BadRequest(new { message = "No se pudo generar la sesión federada." });
        }

        return Ok(new FederatedHandshakeResponse(
            Token: session.Token,
            RedirectUrl: loginControlSettings.DashboardPath,
            ExpiresAt: session.ExpiresAt,
            User: session.User));
    }

    [Authorize]
    [HttpGet("me")]
    public ActionResult<UserResponse> Me()
    {
        var user = authService.GetCurrentUser(User);
        return user is null ? Unauthorized() : Ok(user);
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete("auth_token", CreateDeleteCookieOptions(httpOnly: true));
        Response.Cookies.Delete("session_exp", CreateDeleteCookieOptions(httpOnly: false));
        return NoContent();
    }

    private void AppendSessionCookies(AuthSession session)
    {
        Response.Cookies.Append(
            "auth_token",
            session.Token,
            CreateCookieOptions(session.ExpiresAt, httpOnly: true));
        Response.Cookies.Append(
            "session_exp",
            session.ExpiresAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture),
            CreateCookieOptions(session.ExpiresAt, httpOnly: false));
    }

    private CookieOptions CreateCookieOptions(DateTimeOffset expiresAt, bool httpOnly) =>
        new()
        {
            HttpOnly = httpOnly,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = expiresAt
        };

    private CookieOptions CreateDeleteCookieOptions(bool httpOnly) =>
        new()
        {
            HttpOnly = httpOnly,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        };
}
