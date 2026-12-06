using TableManager.Contracts.Enums;

namespace TableManager.Repositorio.Services;

public class PersistenceService(NobelDisconnectedDao disconnectedDao)
{
    private readonly Lock _lock = new();
    private PersistenceMode _activeMode = PersistenceMode.Connected;
    
    public PersistenceMode ActiveMode { get {lock (_lock) { return _activeMode; } } }

    public void ChangeMode(PersistenceMode mode)
    {
        lock (_lock)
        {
            if (_activeMode == mode) return;

            switch (mode)
            {
                case PersistenceMode.Connected:
                    disconnectedDao.SaveChanges(reload: false);
                    disconnectedDao.UnloadData();
                    break;
                
                case PersistenceMode.Disconnected:
                    disconnectedDao.LoadData();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(mode));
            }
            _activeMode = mode;
        }
    }

    public bool HasChanges()
    {
        lock (_lock)
        {
            return _activeMode == PersistenceMode.Disconnected && disconnectedDao.HasChanges();
        }
    }

    public void SaveChanges()
    {
        lock (_lock)
        {
            if (_activeMode != PersistenceMode.Disconnected) return;
            disconnectedDao.SaveChanges();
        }
    }

    public bool UndoLastChange()
    {
        lock (_lock)
        {
            return _activeMode == PersistenceMode.Disconnected && disconnectedDao.UndoLastChange();
        }
    }
}