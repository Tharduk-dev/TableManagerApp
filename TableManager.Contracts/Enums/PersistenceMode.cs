namespace TableManager.Contracts.Enums;

/// <summary>
/// Modos de acceso a los datos de los premios Nobel. No afecta al DAO de usuarios
/// </summary>
public enum PersistenceMode
{
    // Acceso directo a la base de datos mediante Entity Framework
    Connected,
    
    // Trabajo sobre el DataSet en memoria hasta guardar o cambiar de modo
    Disconnected
}