// Copyright (c) hippieZhou. All rights reserved.

using System.Text.Json;

namespace Lumio.Domain.Helpers;

public static class Json
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        IncludeFields = true,
    };

    public static Task<T?> ToObjectAsync<T>(string value)
    {
        return Task.Run(() => JsonSerializer.Deserialize<T>(value, Options));
    }

    public static Task<string> StringifyAsync(object? value)
    {
        return Task.Run(() => JsonSerializer.Serialize(value, Options));
    }

    public static T? Deserialize<T>(string value)
    {
        return JsonSerializer.Deserialize<T>(value, Options);
    }

    public static string Serialize<T>(T value)
    {
        return JsonSerializer.Serialize(value, Options);
    }
}
