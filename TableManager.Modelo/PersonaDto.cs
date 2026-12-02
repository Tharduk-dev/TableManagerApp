namespace TableManager.Modelo;

public class PersonaDto
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int Edad { get; set; }
    public DateTime FechaNacimiento { get; set; }
}