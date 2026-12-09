namespace TableManager.Contracts.Routing;

/// <summary>
/// Centraliza las rutas utilizadas por los controladores y los clientes HTTP
/// Evita mantener por separado las mismas rutas en la API y en sus consumidores
/// </summary>
public static class Endpoints
{
    private const string Base = "api";

    // Rutas de autenticación y comprobación del token
    public static class Auth
    {
        public const string BasePath = Base + "/auth";
        public const string Check =  "check";
        
        // Rutas para Clientes
        public const string CheckPath = BasePath + "/"  + Check;
    }

    // Rutas para consultar y modificar la persistencia, guardar y deshacer cambios
    public static class Persistence
    {
        public const string BasePath = Base + "/persistence";
        public const string GetMode = "mode";
        public const string ChangeMode = "mode";
        public const string HasChanges = "changes";
        public const string Save = "save";
        public const string Undo = "undo";
        
        // Rutas para clientes
        public const string GetModePath = BasePath + "/" + GetMode;
        public const string ChangeModePath = BasePath + "/" + ChangeMode;
        public const string HasChangesPath = BasePath + "/" + HasChanges;
        public const string SavePath = BasePath + "/" + Save;
        public const string UndoPath = BasePath + "/" + Undo;
    }

    // Rutas CRUD, consultas paginadas y operaciones CSV
    public static class Nobel
    {
        public const string BasePath = Base + "/nobel";
        public const string GetAll = "list";
        public const string GetById = "{id:int}";
        public const string GetLaureates = "laureates";
        public const string Create = "";
        public const string Update = "{id:int}";
        public const string Delete = "{id:int}";
        public const string ValidateCsv = "csv/validate";
        public const string ImportCsv = "csv/import";
        
        // Rutas para clientes
        public const string GetAllPath = BasePath + "/" + GetAll;
        public const string GetLaureatePath = BasePath + "/" + GetLaureates;
        public const string CreatePath = BasePath;
        public const string ValidateCsvPath = BasePath + "/" + ValidateCsv;
        public const string ImportCsvPath = BasePath + "/" + ImportCsv;
        
        // Construir las rutas concretas sustituyendo el ID del registro
        public static string GetByIdPath(int id) => $"{BasePath}/{id}";
        public static string UpdatePath(int id) => $"{BasePath}/{id}";
        public static string DeletePath(int id) => $"{BasePath}/{id}";
    }

    // Rutas de gestión de usuarios
    public static class User
    {
        public const string BasePath = Base + "/user";
        public const string GetAll = "list";
        public const string Create = "";
        public const string ChangeStatus = "{id:int}/status";
        public const string ChangePassword = "password";
        
        //Rutas para clientes
        public const string GetAllPath = BasePath + "/" + GetAll;
        public const string CreatePath = BasePath;
        public const string ChangePasswordPath = BasePath + "/" + ChangePassword;
        
        // Construir la ruta para modificar el estado de una cuenta concreta
        public static string ChangeStatusPath(int id) => $"{BasePath}/{id}/status";
        
    }


    public static class Chat
    {
        public const string BasePath = Base + "/chat";
        public const string SendMessage = "message";
        public const string ClearHistory = "history";
        public const string Routing = "routing";

        // Rutas para clientes
        public const string SendMessagePath = BasePath + "/" + SendMessage;
        public const string ClearHistoryPath = BasePath + "/" + ClearHistory;
        public const string RoutingPath = BasePath + "/" + Routing;
    }

}