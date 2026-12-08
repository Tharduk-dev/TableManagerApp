using Microsoft.OpenApi;

namespace TableManager.Api.Extensions;

/// <summary>
/// Configura Swagger para explorar los endpoints y probar peticiones con JWT
/// </summary>
public static class SwaggerExtensions
{
    public static IServiceCollection AddSwaggerConfiguration(
        this IServiceCollection services)
    {
        // Habilitar el descubrimiento de los endpoints de la API
        services.AddEndpointsApiExplorer();

        services.AddSwaggerGen(options =>
        {
            // Declarar el esquema HTTP Bearer para introducir un JWT en Swagger
            options.AddSecurityDefinition("Bearer",
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Introduce el token JWT"
                });

            // Asociar el esquema Bearer al documento OpenAPI para las pruebas de la API
            options.AddSecurityRequirement(document =>
                new OpenApiSecurityRequirement
                {
                    [new OpenApiSecuritySchemeReference(
                        "Bearer", document)] = []
                });
        });

        return services;
    }
}