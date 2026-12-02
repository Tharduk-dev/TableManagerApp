using System.Globalization;

using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Diagnostics;
using MySql.Data.MySqlClient;

using TableManager.Api.Extensions;
using TableManager.Api.Services;
using TableManager.Modelo;
using TableManager.Repositorio;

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
        
        var connectionString = builder.Configuration.GetConnectionString("MariaDB")
            ?? throw new InvalidOperationException("MariaDB not found");
        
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
        
        
        // Carga temporal de fichero
        var path = Path.Combine(
            AppContext.BaseDirectory, "Data", "personas.csv"
        );

        var personas = new List<PersonaDto>();

        foreach (var linea in File.ReadLines(path).Skip(1))
        {
            var campos = linea.Split(',');

            personas.Add(new PersonaDto
                {
                    Nombre = campos[0],
                    Edad = int.Parse(campos[1]),
                    FechaNacimiento = DateTime.ParseExact(campos[2], "yyyy-MM-dd", CultureInfo.InvariantCulture)
                }
            );
        }

        foreach (var persona in personas)
        {
            Console.WriteLine(
                $"{persona.Nombre}, {persona.Edad}, {persona.FechaNacimiento:yyyy-MM-dd}");
        }
        
        // Configuracion BBDD
        var connectionString = builder.Configuration.GetConnectionString("MariaDB")
            ?? throw new InvalidOperationException("MariaDB not found");
        
        var dao = new PersonaDao(connectionString);
        foreach (var persona in personas)
        {
            await dao.Insert(persona);
        }

        var personasPersisted = await dao.GetAll();
        foreach (var persona in personasPersisted)
        {
            Console.WriteLine($"{persona.Id}, {persona.Nombre}, {persona.Edad}");
        }
        
        await app.RunAsync();
    }
}