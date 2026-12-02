using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using MySql.Data.MySqlClient;

using TableManager.Api.Extensions;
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
        
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSwaggerGen();

        builder.Services.AddJwtAuthentication(builder.Configuration);
        builder.Services.AddAuthorization();
        builder.Services.AddScoped<ITokenService, TokenService>();
        builder.Services.AddScoped<INobelDao, NobelDao>();
        
        var connectionString = builder.Configuration.GetConnectionString("MariaDB")
            ?? throw new InvalidOperationException("MariaDB not found");
        builder.Services.AddDbContext<ApplicationDbContext>(options => 
            options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
            );
        
        var app = builder.Build();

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
        
        
        // Test EntityFramework Core
        using (var scope = app.Services.CreateScope())
        {
            var dao = scope.ServiceProvider.GetRequiredService<INobelDao>();
            var nobelList = await dao.GetAllAsync();
            Console.WriteLine(nobelList.Count);
        }
        
        await app.RunAsync();
    }
}