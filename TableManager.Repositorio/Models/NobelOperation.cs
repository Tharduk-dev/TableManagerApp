using System.Data;
using TableManager.Modelo;

namespace TableManager.Repositorio.Models;

/// <summary>
/// Información necesaria para deshacer una operación realizada en modo desconectado
/// </summary>
/// <param name="Type">Tipo de operación registrada</param>
/// <param name="Before">Valores del registro antes de la operación, cuando existen</param>
/// <param name="After">Valores del registro después de la operación, cuando existen</param>
/// <param name="BeforeState">Estado de la fila antes de la operación, necesario para restaurarla correctamente</param>
/// <param name="BeforeImport">DataSet anterior a una importación, utilizado para revertirla</param>
public record NobelOperation(
    OperationType Type,
    NobelDto? Before,
    NobelDto? After,
    DataRowState BeforeState = DataRowState.Detached,
    DataSet? BeforeImport = null
);