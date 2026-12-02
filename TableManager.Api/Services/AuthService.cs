namespace TableManager.Api.Services;

public class AuthService
{
    public bool ValidateCredentials(string? username, string password)
    {
        return username == "admin" && password == "admin";
    }
}