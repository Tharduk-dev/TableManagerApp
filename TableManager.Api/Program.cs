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

internal class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        
        builder.Services.AddControllers();

        builder.Services.AddSwaggerConfiguration();

        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<TokenService>();
        builder.Services.AddScoped<NobelCsvService>();
        
        builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        builder.Services.AddOptions<BootstrapUserOptions>()
            .Bind(builder.Configuration.GetSection(BootstrapUserOptions.SectionName));
        
        builder.Services.AddPersistence(builder.Configuration);

        //Para el chat
        builder.Services.AddHttpClient();
        //Singleton para tener el MCPServer en conexion
        builder.Services.AddSingleton<MCPClientService>();

        var app = builder.Build();
        
        // Creación de usuario inicial
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var userDao = scope.ServiceProvider.GetRequiredService<IUserDao>();
            if (!await userDao.AnyAsync())
            {
                var options = scope.ServiceProvider.GetRequiredService<IOptions<BootstrapUserOptions>>().Value;
                if (string.IsNullOrWhiteSpace(options.UserName))
                    throw new InvalidOperationException("Sin usuario inicial");
                if (string.IsNullOrWhiteSpace(options.Password) || options.Password.Length < 12)
                    throw new InvalidOperationException("Contraseña no configurada o insuficiente (12 caracteres)");
                
                var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
                var user = new User { UserName = options.UserName.Trim(), IsActive = true };
                user.PasswordHash = hasher.HashPassword(user, options.Password);
                await userDao.InsertAsync(user);
            }
        }
        
        app.UsePersistence();

        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
            app.UseSwagger();
            app.UseSwaggerUI();
        }
        else
        {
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

        app.UseRouting();
        
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapControllers();
        
        await app.RunAsync();
    }
}