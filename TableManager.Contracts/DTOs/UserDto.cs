namespace TableManager.Contracts.DTOs;

public record UserDto(
    int Id,
    string UserName,
    bool IsActive
);