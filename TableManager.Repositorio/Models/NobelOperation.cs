using System.Data;
using TableManager.Modelo;

namespace TableManager.Repositorio.Models;

public record NobelOperation(
    OperationType Type,
    NobelDto? Before,
    NobelDto? After,
    DataRowState BeforeState = DataRowState.Detached,
    DataSet? BeforeImport = null
);