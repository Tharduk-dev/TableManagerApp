using System.Text;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;

using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using TableManager.Modelo;
using TableManager.Api.Options;

namespace TableManager.Api.Services;

/// <summary>
/// Genera los JWT utilizados por los clientes para autenticarse en la API
/// </summary>
/// <param name="options">Configuración tipada del emisor, destinatario y clave de firma</param>
public class TokenService(IOptions<JwtOptions> options)
{
    // Crear un token para un usuario previamente autenticado
    public string GenerateToken(User user)
    {
        // Construir la clave simétrica a partir de la configuración de la API
        var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Value.Key));

        // Preparar la firma HMAC-SHA256 del token
        var credentials = new SigningCredentials(
            securityKey,
            SecurityAlgorithms.HmacSha256
        );

        // Definir el emisor, destinatario, identidad del usuario y expiración
        var token = new JwtSecurityToken(
            issuer: options.Value.Issuer,
            audience: options.Value.Audience,
            // Guardar el ID real en NameIdentifier y el nombre de usuario en Name
            // El backend recuperará el ID desde el JWT en operaciones protegidas
            claims: [ 
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName) 
            ],
            expires: DateTime.Now.AddMinutes(30), // 30 minutos como se requiere
            signingCredentials: credentials
        );
        
        // Serializar el token al formato compacto que se enviará como Bearer
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}