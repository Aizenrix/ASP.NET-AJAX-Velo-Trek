namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO проекта (ответ).
/// </summary>
public class ProjectDto
{
    /// <summary>Идентификатор.</summary>
    public int Id { get; set; }

    /// <summary>Название.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Количество задач в проекте.</summary>
    public int TaskCount { get; set; }
}
