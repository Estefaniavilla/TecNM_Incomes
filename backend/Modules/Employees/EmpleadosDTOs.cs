using System.ComponentModel.DataAnnotations;

namespace TecNM.Api.Modules.Empleados;

/// <summary>
/// Data Transfer Object representing employee user accounts (cajeros, administradores).
/// </summary>
public sealed record EmpleadoDTO(
    Guid Id,
    string Username,
    string Name,
    string Email,
    string Role,
    bool IsActive,
    DateTimeOffset? CreatedAt = null);

/// <summary>
/// Request payload for creating a new employee user account.
/// </summary>
public sealed record CrearEmpleadoRequest(
    [Required(ErrorMessage = "El nombre de usuario (Username) es obligatorio.")]
    [StringLength(50, MinimumLength = 3, ErrorMessage = "El nombre de usuario debe tener entre 3 y 50 caracteres.")]
    string Username,

    [Required(ErrorMessage = "El nombre completo es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    string Name,

    [Required(ErrorMessage = "El correo electrónico institucional es obligatorio.")]
    [EmailAddress(ErrorMessage = "El formato de correo electrónico no es válido.")]
    string Email,

    [StringLength(50)]
    string? Role,

    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres.")]
    string? Password);

/// <summary>
/// Request payload for updating an employee's profile, role, or credentials.
/// </summary>
public sealed record ActualizarEmpleadoRequest(
    [Required(ErrorMessage = "El nombre completo es obligatorio.")]
    [StringLength(150, MinimumLength = 3, ErrorMessage = "El nombre debe tener entre 3 y 150 caracteres.")]
    string Name,

    [Required(ErrorMessage = "El correo electrónico institucional es obligatorio.")]
    [EmailAddress(ErrorMessage = "El formato de correo electrónico no es válido.")]
    string Email,

    [StringLength(50)]
    string? Role,

    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos 6 caracteres si se proporciona.")]
    string? Password);
