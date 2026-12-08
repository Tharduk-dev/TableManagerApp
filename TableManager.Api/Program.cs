using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;

using TableManager.Api.Extensions;
using TableManager.Api.Options;
using TableManager.Api.Services;
using TableManager.Modelo;
using TableManager.Repositorio;
using TableManager.Repositorio.Data;
using TableManager.Repositorio.Interfaces;

namespace TableManager.Api;

/// <summary>
/// Punto de entrada de la API.
/// Configura los servicios, prepara el usuario inicial y establece el pipeline HTTP antes de iniciar el servidor
/// </summary>
internal class Program
{
    public static async Task Main(string[] args)
    {
        // Crear el host web y cargar la configuración del entorno
        var builder = WebApplication.CreateBuilder(args);
        
        // Registrar los controladores y la documentación de la API
        builder.Services.AddControllers();

        builder.Services.AddSwaggerConfiguration();

        // Registrar la autenticación JWT y los servicios que se resuelven por petición
        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<TokenService>();
        builder.Services.AddScoped<NobelCsvService>();
        
        // Utilizar el PasswordHasher de ASP.NET Core Identity sin incorporar Identity completo
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        
        // Vincular las opciones del usuario inicial (su validación es necesaria solo si no hay usuarios)
        builder.Services.AddOptions<BootstrapUserOptions>()
            .Bind(builder.Configuration.GetSection(BootstrapUserOptions.SectionName));
        
        // Registrar los DAO y la configuración del modo de persistencia
        builder.Services.AddPersistence(builder.Configuration);

        //Para el chat
        builder.Services.AddHttpClient();
        //Singleton para tener el MCPServer en conexion
        builder.Services.AddSingleton<MCPClientService>();
        //IA
        builder.Services.AddSingleton<LocalLlmService>();


        // Construir la aplicación con los servicios registrados
        var app = builder.Build();
        
        // Creación de usuario inicial
        // Crear un ámbito para resolver el DAO y el hasher antes de atender peticiones.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            // Aplicar las migraciones pendientes antes de acceder a los datos
            var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.MigrateAsync();
            
            var userDao = scope.ServiceProvider.GetRequiredService<IUserDao>();
            // Crear el usuario inicial únicamente cuando la tabla de usuarios está vacía
            if (!await userDao.AnyAsync())
            {
                
                // Leer las credenciales iniciales y detener el arranque si no cumplen los requisitos
                var options = scope.ServiceProvider.GetRequiredService<IOptions<BootstrapUserOptions>>().Value;
                if (string.IsNullOrWhiteSpace(options.UserName))
                    throw new InvalidOperationException("Sin usuario inicial");
                if (string.IsNullOrWhiteSpace(options.Password) || options.Password.Length < 12)
                    throw new InvalidOperationException("Contraseña no configurada o insuficiente (12 caracteres)");
                
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
                var user = new User { UserName = options.UserName.Trim(), IsActive = true };
                
                // Guardar el hash de la contraseña en lugar de la contraseña en texto plano
                user.PasswordHash = hasher.HashPassword(user, options.Password);
                await userDao.InsertAsync(user);
            }
        }
        
        // Aplicar el modo inicial y activar la monitorización de cambios de configuración
        app.UsePersistence();

        // En desarrollo mostrar información de diagnóstico y habilitar Swagger
        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
            app.UseSwagger();
            app.UseSwaggerUI();
        }
        else
        {
            // En otros entornos registrar las excepciones y devolver un error genérico al cliente
            app.UseExceptionHandler(errorApp =>
            {
                errorApp.Run(async context =>
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    context.Response.ContentType = "text/html";
                    
                    var exceptionHandleFeature = context.Features.Get<IExceptionHandlerFeature>();
                    if (exceptionHandleFeature != null)
                    {
                        var logger = app.Services.GetRequiredService<ILogger<Program>>();
                        logger.LogError(exceptionHandleFeature.Error, "Se produjo una excepción");
                        await context.Response.WriteAsync("Ocurrió un error en el servidor");
                    }
                });
            });
        }

        // Resolver la ruta antes de aplicar la autenticación y la autorización
        app.UseRouting();
        
        // Identificar al usuario mediante el JWT antes de comprobar el acceso a la ruta
        app.UseAuthentication();
        app.UseAuthorization();

        // Publicar los endpoints definidos en los controladores
        app.MapControllers();

        //TEST BORRAR
        if (app.Environment.IsDevelopment())
        {
            app.MapGet("/test-local-llm", async (
                LocalLlmService llm,
                CancellationToken cancellationToken) =>
            {
                var response = await llm.GenerateAsync(
                    "Explica brevemente quién fue Albert Einstein.",
                    cancellationToken);

                return Results.Ok(new { response });
            });
        }



        Console.WriteLine($"ENTORNO ACTUAL: {app.Environment.EnvironmentName}");
        // Iniciar el servidor y mantenerlo en ejecución de forma asíncrona
        await app.RunAsync();
    }
}