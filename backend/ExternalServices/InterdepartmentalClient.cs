using System.Net.Http.Json;

namespace TecNM.Api.ExternalServices;

/// <summary>
/// Response returned by the external interdepartmental academic validation service.
/// </summary>
public sealed record ExternalStudentValidationResult(
    string Matricula,
    bool ExternalServiceConfigured,
    bool ExternalReachable,
    string Source,
    string AcademicStatus,
    bool HasExternalScholarship,
    string Message,
    DateTimeOffset CheckedAt);

/// <summary>
/// Typed HTTP client for consuming external interdepartmental web services
/// (e.g., Control Escolar / Becas) configured via ExternalServices__ControlEscolarUrl.
/// </summary>
public sealed class InterdepartmentalClient(
    HttpClient httpClient,
    IConfiguration configuration)
{
    public async Task<ExternalStudentValidationResult> ValidateStudentStatusAsync(
        string matricula,
        CancellationToken cancellationToken = default)
    {
        var baseUrl = configuration["ExternalServices:ControlEscolarUrl"]?.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            return new ExternalStudentValidationResult(
                Matricula: matricula,
                ExternalServiceConfigured: false,
                ExternalReachable: false,
                Source: "LocalFallback",
                AcademicStatus: "VERIFICADO_LOCAL",
                HasExternalScholarship: false,
                Message: "Servicio interdepartamental externo no configurado (ExternalServices__ControlEscolarUrl); usando padrón local.",
                CheckedAt: DateTimeOffset.UtcNow);
        }

        try
        {
            var apiKey = configuration["ExternalServices:ApiKey"];
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"{baseUrl}/api/alumnos/{Uri.EscapeDataString(matricula)}");

            if (!string.IsNullOrWhiteSpace(apiKey))
            {
                request.Headers.TryAddWithoutValidation("X-Api-Key", apiKey);
            }

            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new ExternalStudentValidationResult(
                    Matricula: matricula,
                    ExternalServiceConfigured: true,
                    ExternalReachable: false,
                    Source: baseUrl,
                    AcademicStatus: "NO_DISPONIBLE",
                    HasExternalScholarship: false,
                    Message: $"El servicio externo respondió HTTP {(int)response.StatusCode}.",
                    CheckedAt: DateTimeOffset.UtcNow);
            }

            var payload = await response.Content.ReadFromJsonAsync<ExternalStudentPayload>(cancellationToken);
            return new ExternalStudentValidationResult(
                Matricula: matricula,
                ExternalServiceConfigured: true,
                ExternalReachable: true,
                Source: baseUrl,
                AcademicStatus: payload?.Estatus ?? "ACTIVO",
                HasExternalScholarship: payload?.TieneBeca ?? false,
                Message: "Estatus validado en tiempo real con el servicio interdepartamental externo.",
                CheckedAt: DateTimeOffset.UtcNow);
        }
        catch (Exception ex)
        {
            return new ExternalStudentValidationResult(
                Matricula: matricula,
                ExternalServiceConfigured: true,
                ExternalReachable: false,
                Source: baseUrl,
                AcademicStatus: "ERROR_CONEXION",
                HasExternalScholarship: false,
                Message: $"No se pudo conectar al servicio interdepartamental: {ex.Message}",
                CheckedAt: DateTimeOffset.UtcNow);
        }
    }

    private sealed record ExternalStudentPayload(string? Estatus, bool? TieneBeca);
}
