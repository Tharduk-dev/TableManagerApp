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

    public static class Nobel
    {
        public const string BasePath = Base + "/nobel";
        public const string GetAll = "";
        public const string GetById = "{id:int}";
        public const string Create = "";
        public const string Update = "{id:int}";
        public const string Delete = "{id:int}";
    }
}