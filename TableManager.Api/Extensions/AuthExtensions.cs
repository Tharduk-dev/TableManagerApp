using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using TableManager.Api.Options;

namespace TableManager.Api.Extensions;

/// <summary>
/// Centraliza el registro de la autenticación JWT y su configuración mediante Options.
/// </summary>
public static class AuthExtensions
{
    // Registrar las opciones tipadas y el esquema de autenticación Bearer
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration
    )
    {
        // Vincular la sección Jwt de la configuración y comprobar sus valores al arrancar
        // HS256 requiere una clave de al menos 32 bytes
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(o => 
                Encoding.UTF8.GetByteCount(o.Key) >= 32,
                "Key incorrecta")
            .Validate(o =>
                !string.IsNullOrWhiteSpace(o.Issuer),
                "No se encuentra Issuer")
            .Validate(o =>
                !string.IsNullOrWhiteSpace(o.Audience),
                "No se encuentra Audience")
            .ValidateOnStart();

        // Establecer JWT Bearer como esquema de autenticación predeterminado
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();

        // Configurar la validación de los tokens recibidos utilizando las opciones JWT
        services.AddOptions<JwtBearerOptions>(
                JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;

                // Validar emisor, destinatario, vigencia y clave de firma del JWT
                options.TokenValidationParameters = new()
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Key))
                };
            });
                
        return services;
    }
}