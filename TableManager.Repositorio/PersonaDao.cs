using MySql.Data.MySqlClient;
using TableManager.Modelo;

namespace TableManager.Repositorio;

public class PersonaDao(string connectionString)
{
    public async Task Insert(PersonaDto persona)
    {
        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        const string query = """
            INSERT INTO personas (nombre, edad, fecha_nacimiento)
            VALUES (@nombre, @edad, @fecha_nacimiento)
        """;
        
        using var cmd = new MySqlCommand(query, connection);

        cmd.Parameters.AddWithValue("@nombre", persona.Nombre);
        cmd.Parameters.AddWithValue("@edad", persona.Edad);
        cmd.Parameters.AddWithValue("@fecha_nacimiento", persona.FechaNacimiento);
        await cmd.ExecuteNonQueryAsync();
        
        persona.Id = (int)cmd.LastInsertedId;
    }

    public async Task<List<PersonaDto>> GetAll()
    {
        var personas = new List<PersonaDto>();

        await using var connection = new MySqlConnection(connectionString);
        await connection.OpenAsync();

        const string query = "SELECT * FROM personas";

        await using var cmd = new MySqlCommand(query, connection);
        await using var reader = await cmd.ExecuteReaderAsync();

        while (await reader.ReadAsync())
        {
            personas.Add(new PersonaDto
            {
                Id = reader.GetInt32(0),
                Nombre = reader.GetString(1),
                Edad = reader.GetInt32(2),
                FechaNacimiento = reader.GetDateTime(3)

            });
        }
        return personas;
    }
}