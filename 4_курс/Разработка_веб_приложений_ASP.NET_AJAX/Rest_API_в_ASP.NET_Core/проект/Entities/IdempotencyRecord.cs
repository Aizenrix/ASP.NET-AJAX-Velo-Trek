namespace TaskFlowApi.Entities;

/// <summary>
/// Запись идемпотентности для защиты POST от дублей.
/// </summary>
public class IdempotencyRecord
{
    /// <summary>Ключ идемпотентности (GUID).</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Хэш тела запроса.</summary>
    public string RequestBodyHash { get; set; } = string.Empty;

    /// <summary>Сохранённое тело ответа.</summary>
    public string ResponseBody { get; set; } = string.Empty;

    /// <summary>HTTP-код ответа.</summary>
    public int StatusCode { get; set; }

    /// <summary>Дата создания записи.</summary>
    public DateTime CreatedAt { get; set; }
}
