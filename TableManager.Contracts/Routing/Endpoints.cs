namespace TableManager.Contracts.Routing;

public static class Endpoints
{
    private const string Base = "api";

    public static class Auth
    {
        public const string BasePath = Base + "/auth";
        public const string Check =  "check";
        
        // Rutas para Clientes
        public const string CheckPath = BasePath + "/"  + Check;
    }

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

    public static class Nobel
    {
        public const string BasePath = Base + "/nobel";
        public const string GetAll = "list";
        public const string GetById = "{id:int}";
        public const string Create = "";
        public const string Update = "{id:int}";
        public const string Delete = "{id:int}";
        public const string ValidateCsv = "csv/validate";
        public const string ImportCsv = "csv/import";
        
        // Rutas para clientes
        public const string GetAllPath = BasePath + "/" + GetAll;
        public const string CreatePath = BasePath;
        public const string ValidateCsvPath = BasePath + "/" + ValidateCsv;
        public const string ImportCsvPath = BasePath + "/" + ImportCsv;
        
        public static string GetByIdPath(int id) => $"{BasePath}/{id}";
        public static string UpdatePath(int id) => $"{BasePath}/{id}";
        public static string DeletePath(int id) => $"{BasePath}/{id}";
    }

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
        
        public static string ChangeStatusPath(int id) => $"{BasePath}/{id}/status";
        
    }


    public static class Chat
    {
        public const string BasePath = Base + "/chat";
        public const string SendMessage = "message";
        public const string ClearHistory = "history";

        // Rutas para clientes
        public const string SendMessagePath = BasePath + "/" + SendMessage;
        public const string ClearHistoryPath = BasePath + "/" + ClearHistory;
    }

}