using System.Data;
using System.Diagnostics;
using MySql.Data.MySqlClient;
using TableManager.Contracts.DTOs;
using TableManager.Contracts.Enums;
using TableManager.Modelo;
using TableManager.Repositorio.Extensions;
using TableManager.Repositorio.Interfaces;
using TableManager.Repositorio.Mappers;
using TableManager.Repositorio.Models;

namespace TableManager.Repositorio;

/// <summary>
/// Implementación desconectada de INobelDao mediante ADO.NET.
/// Mantiene el DataSet en memoria, permite guardar sus cambios en MariaDB y registra operaciones para deshacerlas
/// </summary>
/// <param name="connectionString">Cadena de conexión utilizada al cargar o guardar el DataSet</param>
public class NobelDisconnectedDao(string connectionString) : INobelDao
{
    // Siguiente identificador provisional positivo para nuevos registros en memoria
    private int _nextId;
    
    // Contiene los datos y sus estados de fila mientras está activo el modo desconectado
    private DataSet? _dataSet;
    
    // Usamos stack por ser una pila donde el primero es el último generado
    private readonly Stack<NobelOperation> _history = new(); 
    
    // Proteger los accesos al DataSet y al historial frente a operaciones simultáneas
    private readonly Lock _lock = new();
    
    // Acceder a la tabla cargada; no se puede operar si el DataSet no está inicializado
    private DataTable Table => _dataSet?.Tables["nobel"]
        ?? throw new InvalidOperationException("El DataSet no está inicializado");
    
    // Consultar los registros en memoria; excluir filas eliminadas pendientes de guardar
    // Se devuelve Task para respetar el contrato común, aunque la consulta es síncrona
    public Task<List<NobelDto>> GetAllAsync()
    {
        lock (_lock)
        {
            var table = Table.AsEnumerable()
                .Where(row => row.RowState != DataRowState.Deleted)
                .Select(DataRowMapper<NobelDto>.ToDto).ToList();
            return Task.FromResult(table);
        }
    }

    // Buscar una fila por su clave primaria, sin devolver registros marcados como eliminados
    public Task<NobelDto?> GetByIdAsync(int id)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(id);
            return Task.FromResult(
                row is null || row.RowState == DataRowState.Deleted 
                    ? null
                    : DataRowMapper<NobelDto>.ToDto(row)
            );
        }
    }
    
    // Crear una fila en memoria y registrar la inserción en el historial
    public Task<bool> InsertAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            var nobelList = Table.AsEnumerable()
                .Where(row => row.RowState != DataRowState.Deleted)
                .Select(DataRowMapper<NobelDto>.ToDto).ToList();
            
            // Si es una nueva inserción
            if (nobel.LaureateId == 0)
            {
                nobel.LaureateId = nobelList.Select(n => n.LaureateId).DefaultIfEmpty(0).Max() + 1;
            }
            // Si devolvemos el LaureateId de un registro existente reusamos su LaureateId
            else
            {
                var existing = nobelList
                    .Where(n => n.LaureateId == nobel.LaureateId)
                    .OrderByDescending(n => n.Year)
                    .ThenBy(n => n.Id)
                    .FirstOrDefault();
                
                if (existing is null) return Task.FromResult(false);
                
                nobel.CopyLaureateFrom(existing);
            }
            
            var row = Table.NewRow();
            DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
            row[nameof(NobelDto.Id)] = _nextId;
            Table.Rows.Add(row);
            
            // Devolver el ID provisional al modelo recibido y avanzar el contador
            nobel.Id = _nextId;
            _nextId++;
            
            // historial
            var operation = new NobelOperation(OperationType.Insert, null, DataRowMapper<NobelDto>.ToDto(row));
            _history.Push(operation);
            
            return Task.FromResult(true);
        }
    }

    // Actualizar una fila existente y guardar sus valores y estado anteriores para deshacer
    public Task UpdateAsync(NobelDto nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is null) throw new KeyNotFoundException("Nobel no encontrado");
            if (row.RowState == DataRowState.Deleted) throw new InvalidOperationException("Nobel no existe");
            
            // Guardar los valores y el estado de la fila antes de modificarla
            var before = DataRowMapper<NobelDto>.ToDto(row);
            var beforeState = row.RowState;
            
            DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
            
            // Capturar el resultado de la modificación en un objeto independiente
            var after = DataRowMapper<NobelDto>.ToDto(row);
            
            var operation = new NobelOperation(OperationType.Update, before, after, beforeState);
            _history.Push(operation);
            
            return Task.CompletedTask;
        }
    }

    // Eliminar una fila en memoria sin perder la información necesaria para deshacer la operación
    public Task DeleteAsync(NobelDto  nobel)
    {
        lock (_lock)
        {
            var row = Table.Rows.Find(nobel.Id);
            if (row is not null && row.RowState != DataRowState.Deleted)
            {
                // Guardar los datos y el estado antes de eliminar la fila
                var before = DataRowMapper<NobelDto>.ToDto(row);
                var beforeState = row.RowState;
                
                // Una fila existente queda marcada como Deleted; una fila Added se retira de la tabla
                row.Delete();
                
                var operacion = new NobelOperation(OperationType.Delete, before, null, beforeState);
                _history.Push(operacion);
            }
            return Task.CompletedTask;
        }
    }

    // Consultar los estados de fila para detectar modificaciones pendientes de persistir
    public bool HasChanges()
    {
        lock (_lock)
        {
            return _dataSet?.HasChanges() ?? false;
        }
    }
    
    // Cargar la tabla nobel y su esquema desde MariaDB al entrar en modo desconectado
    public void LoadData()
    {
        lock (_lock)
        {
            // No sustituir un DataSet que ya está cargado
            if (_dataSet is not null) return;
            var query = "SELECT * FROM nobel";
            
            using var connection = new MySqlConnection(connectionString);
            using var adapter = new MySqlDataAdapter(query, connection);
            
            connection.Open();

            // Importar también la clave primaria para poder buscar filas mediante Rows.Find
            adapter.MissingSchemaAction = MissingSchemaAction.AddWithKey;

            var dataSet = new DataSet();
            adapter.Fill(dataSet, "nobel");

            // Consultar el próximo AUTO_INCREMENT de MariaDB como punto de partida para los IDs en memoria
            query = """
                SELECT AUTO_INCREMENT
                FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE()
                AND TABLE_NAME = 'nobel'
            """;
            
            using var sqlQuery = new MySqlCommand(query, connection);
            _nextId = Convert.ToInt32(sqlQuery.ExecuteScalar());
            
            var idColumn = dataSet.Tables["nobel"]!.Columns[nameof(NobelDto.Id)]!;
            
            // Desactivar el autoincremento del DataColumn para asignar los IDs provisionalmente por código
            idColumn.AutoIncrement = false;
            _dataSet = dataSet;
        }
    }

    // Liberar los datos al abandonar el modo desconectado
    public void UnloadData()
    {
        lock (_lock)
        {
            // No descargar el DataSet mientras haya cambios pendientes de guardar
            if (_dataSet?.HasChanges() == true)
                throw new InvalidOperationException("Existen cambios pendientes de guardar");
            
            _dataSet?.Dispose();
            _dataSet = null;
            ClearHistory();
        }
    }
    
    // Trasladar los cambios pendientes a MariaDB en una transacción
    // Reload: Si se permanece en modo desconectado, recargar los datos desde la base de datos.
    public void SaveChanges(bool reload = true)
    {
        lock (_lock)
        {
            if (_dataSet is null) return;
            // Si no hay cambios pendientes, limpiar igualmente el historial.
            if (!_dataSet.HasChanges())
            {
                ClearHistory();
                return;
            }
            
            var query = "SELECT * FROM nobel";
            
            using var connection = new MySqlConnection(connectionString);
            using var adapter = new MySqlDataAdapter(query, connection);
            
            // Generar los comandos INSERT, UPDATE y DELETE a partir de la consulta y su esquema
            using var builder = new MySqlCommandBuilder(adapter);
            
            connection.Open();
            using var transaction = connection.BeginTransaction();
            
            using var insertCommand = (MySqlCommand)builder.GetInsertCommand().Clone();
            using var updateCommand = (MySqlCommand)builder.GetUpdateCommand().Clone();
            using var deleteCommand = (MySqlCommand)builder.GetDeleteCommand().Clone();
            
            // Desvincular el generador para que no modifique los comandos
            builder.DataAdapter = null;
            
            adapter.InsertCommand = insertCommand;
            adapter.UpdateCommand = updateCommand;
            adapter.DeleteCommand = deleteCommand;
            
            // Vincular los tres comandos a la misma transacción
            adapter.InsertCommand.Transaction = transaction;
            adapter.UpdateCommand.Transaction = transaction;
            adapter.DeleteCommand.Transaction = transaction;
            
            // No recuperar resultados individuales de cada operación.
            adapter.InsertCommand.UpdatedRowSource = UpdateRowSource.None;
            adapter.UpdateCommand.UpdatedRowSource = UpdateRowSource.None;
            adapter.DeleteCommand.UpdatedRowSource = UpdateRowSource.None;
            
            // Enviar las operaciones agrupadas en lotes de 100.
            adapter.UpdateBatchSize = 100;

            // Evitar que el adaptador acepte cada fila antes de confirmar la transacción
            // Así se conservan los estados pendientes si falla la actualización
            adapter.AcceptChangesDuringUpdate = false;

            try
            {
                // Monitorizamos el rendimiento
                var stopwatch = Stopwatch.StartNew();
                var affectedRows = adapter.Update(Table);
                
                transaction.Commit();
                
                stopwatch.Stop();
                Console.WriteLine($"Volcado: {affectedRows} filas en {stopwatch.Elapsed.TotalSeconds:F2} segundos");
            }
            catch 
            {
                // Revertir la transacción si falla y propagar el error al llamador
                transaction.Rollback();
                throw;
            }
            
            // Aceptar los cambios en memoria solo después del commit y eliminar el historial anterior
            _dataSet.AcceptChanges();
            ClearHistory();

            // Omitir la recarga si vamos a salir del modo desconectado
            // De lo contrario recargar para recuperar los IDs definitivos y el estado de la base de datos
            if (!reload) return;
            _dataSet.Dispose();
            _dataSet = null;
            LoadData();
        }
    }

    // Revertir la última operación registrada sin afectar a las anteriores
    public bool UndoLastChange()
    {
        lock (_lock)
        {
            if (_dataSet is null) return false;
            if (_history.Count == 0) return false;

            // Consultar la última operación sin retirarla todavía de la pila
            var operation = _history.Peek();

            switch (operation.Type)
            {
                // Deshacer una inserción eliminando la fila que se había añadido
                case OperationType.Insert:
                {
                    var row = Table.Rows.Find(operation.After!.Id)!;
                    row.Delete();
                    break;
                }
                
                // Si antes estaba sin modificar, RejectChanges recupera los valores originales
                // Si ya tenía cambios, restaurar los valores anteriores a esta operación
                case OperationType.Update:
                {
                    var row = Table.Rows.Find(operation.Before!.Id)!;
                    if (operation.BeforeState == DataRowState.Unchanged)
                        row.RejectChanges();
                    else
                        DataRowMapper<NobelDto>.ToRow(operation.Before, row, nameof(NobelDto.Id));
                    break;
                }
                
                // Restaurar una fila eliminada teniendo en cuenta su estado anterior
                case OperationType.Delete:
                {
                    var before = operation.Before!;
                    
                    // Una fila añadida y eliminada antes de guardar se retira de la tabla; crearla de nuevo
                    if (operation.BeforeState == DataRowState.Added)
                    {
                        var row = Table.NewRow();
                        DataRowMapper<NobelDto>.ToRow(before, row);
                        Table.Rows.Add(row);
                    }
                    else
                    {
                        // Buscar la fila marcada como Deleted utilizando la versión original de su ID
                        var row = Table.AsEnumerable().Single(r =>
                            r.RowState == DataRowState.Deleted
                            && r.Field<int>("Id", DataRowVersion.Original) == before.Id
                        );

                        row.RejectChanges();

                        // Después de RejectChanges, restaurar también las modificaciones previas si existían
                        if (operation.BeforeState == DataRowState.Modified)
                            DataRowMapper<NobelDto>.ToRow(before, row, nameof(NobelDto.Id));
                    }

                    break;
                }
                
                // Revertir la importación completa recuperando el DataSet anterior
                case OperationType.Import:
                {
                    _dataSet.Dispose();
                    
                    // Recuperar los datos anteriores; el contador de IDs no se retrocede
                    _dataSet = operation.BeforeImport!;
                    break;
                }
            }

            // Retirar la operación del historial únicamente después de revertirla
            _history.Pop();
            return true;
        }
    }

    // Importar sobre una copia de trabajo del DataSet y conservar el original para deshacer
    public Task<int> ImportAsync(List<NobelDto> nobels, ImportMode mode)
    {
        lock (_lock)
        {
            var original = _dataSet ?? throw new InvalidOperationException("Sin dataset activo");
            
            // Trabajar con una copia para no alterar el DataSet activo durante la preparación
            var working = original.Copy();
            var table = working.Tables["nobel"]!;
            var nextId = _nextId;
            
            // Materializar las filas vigentes antes de modificarlas
            var rows = table.AsEnumerable()
                .Where(r => r.RowState != DataRowState.Deleted)
                .ToList();
            
            // Marcar los registros existentes como eliminados si se sustituye el contenido
            if (mode == ImportMode.Replace)
                foreach (var row in rows)
                    row.Delete();
            else
            {
                // En modo incremental, descartar claves que ya existen y duplicados en la lista recibida
                var keys = rows.Select(DataRowMapper<NobelDto>.ToDto)
                    .Select(n => n.GetImportKey())
                    .ToHashSet();
                
                nobels = nobels.Where(n => keys.Add(n.GetImportKey())).ToList();
            }

            // Descartar la copia si no hay registros para incorporar
            if (nobels.Count == 0)
            {
                working.Dispose();
                return Task.FromResult(0);
            }

            // Añadir los registros restantes asignando IDs provisionales a las nuevas filas
            foreach (var nobel in nobels)
            {
                var row = table.NewRow();
                DataRowMapper<NobelDto>.ToRow(nobel, row, nameof(NobelDto.Id));
                row[nameof(NobelDto.Id)] = nextId++;
                table.Rows.Add(row);
            }

            // Conservar el DataSet original para revertir toda la importación como una sola operación
            var operation = new NobelOperation(OperationType.Import, null, null, BeforeImport: original);
            _history.Push(operation);

            // Publicar la copia como DataSet activo y actualizar el contador de IDs
            _dataSet = working;
            _nextId = nextId;
            
            return Task.FromResult(nobels.Count);
        }
    }

    // Aplicar sobre los datos en memoria los mismos filtros y paginación que en el DAO conectado
    public async Task<PagedResult<NobelDto>> QueryAsync(NobelQuery query)
    {
        var nobelList = await GetAllAsync();
        
        // Convertir la lista en IQueryable para reutilizar la extensión de filtros
        var source = nobelList.AsQueryable().ApplyFilters(query);
        var totalCount = source.Count();
        var items = new List<NobelDto>();

        // Recuperar solo los elementos de la página solicitada si existe
        if ((long)(query.Page - 1) * query.PageSize < totalCount)
        {
            items = source.OrderBy(n => n.Id)
                .Skip((query.Page - 1) * query.PageSize)
                .Take(query.PageSize).ToList();
        }
        
        return new PagedResult<NobelDto>(items, query.Page, query.PageSize, totalCount);
    }

    // Vaciar el historial y liberar las copias anteriores del DataSet conservadas por importaciones
    private void ClearHistory()
    {
        while (_history.TryPop(out var operation))
            operation.BeforeImport?.Dispose();
    }
}