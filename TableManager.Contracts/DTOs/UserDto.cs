namespace TableManager.Contracts.DTOs;

/// <summary>
/// Representación pública del usuario, sin incluir el hash de su contraseña
/// </summary>
public record UserDto(
    int Id,
    string UserName,
    bool IsActive
);