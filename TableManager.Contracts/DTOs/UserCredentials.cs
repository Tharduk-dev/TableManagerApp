namespace TableManager.Contracts.DTOs;

/// <summary>
/// Credenciales enviadas al endpoint de autenticación para solicitar un JWT
/// </summary>
public class UserCredentials
{
    public string UserName { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}