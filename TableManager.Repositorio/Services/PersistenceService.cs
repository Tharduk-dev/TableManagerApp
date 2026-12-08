using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Services;

/// <summary>
/// Mantiene el modo de persistencia activo y coordina las transiciones entre MariaDB y DataSet
/// </summary>
/// <param name="disconnectedDao">DAO que mantiene el DataSet y sus cambios pendientes</param>
public class PersistenceService(NobelDisconnectedDao disconnectedDao)
{
    // Serializar el acceso al estado de persistencia y sus operaciones de control
    private readonly Lock _lock = new();
    
    // Estado inicial interno; al arrancar se aplica el modo de la configuración
    private PersistenceMode _activeMode = PersistenceMode.Connected;
    
    // Consultar el modo de forma sincronizada
    public PersistenceMode ActiveMode { get {lock (_lock) { return _activeMode; } } }

    // Ejecutar la transición completa y actualizar el estado solo si se completa
    public void ChangeMode(PersistenceMode mode)
    {
        lock (_lock)
        {
            // No repetir la transición si ya está activo el modo solicitado
            // Esto evita una segunda carga o guardado cuando el monitor detecta el cambio del JSON
            if (_activeMode == mode) return;

            switch (mode)
            {
                // Guardar los cambios pendientes antes de liberar el DataSet
                case PersistenceMode.Connected:
                    disconnectedDao.SaveChanges(reload: false); // No recargarlo porque pasamos a conectado
                    disconnectedDao.UnloadData();
                    break;
                
                // Cargar los datos de MariaDB en memoria al pasar a modo desconectado
                case PersistenceMode.Disconnected:
                    disconnectedDao.LoadData();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
            
            // Actualizar el modo efectivo después de ejecutar correctamente la transición
            _activeMode = mode;
        }
    }

    // Solo el modo desconectado puede contener cambios pendientes de persistir
    public bool HasChanges()
    {
        lock (_lock)
        {
            return _activeMode == PersistenceMode.Disconnected && disconnectedDao.HasChanges();
        }
    }

    // Guardar los cambios del DataSet si está activo el modo desconectado
    public void SaveChanges()
    {
        lock (_lock)
        {
            if (_activeMode != PersistenceMode.Disconnected) return;
            disconnectedDao.SaveChanges();
        }
    }

    // Permitir deshacer únicamente en modo desconectado
    public bool UndoLastChange()
    {
        lock (_lock)
            return _activeMode == PersistenceMode.Disconnected && disconnectedDao.UndoLastChange();
    }
}