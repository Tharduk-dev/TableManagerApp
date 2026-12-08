using System.Text.Json;

namespace TableManager.Contracts.DTOs;

public record ChatResponse(string Message, JsonElement? Rows = null);
