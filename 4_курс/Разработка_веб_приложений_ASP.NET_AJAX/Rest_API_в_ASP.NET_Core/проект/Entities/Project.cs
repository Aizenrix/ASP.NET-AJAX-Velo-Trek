namespace TaskFlowApi.Entities;

/// <summary>
/// Проект.
/// </summary>
public class Project
{
    /// <summary>Идентификатор проекта.</summary>
    public int Id { get; set; }

    /// <summary>Название проекта.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Описание проекта.</summary>
    public string? Description { get; set; }

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Задачи проекта.</summary>
    public ICollection<TaskItem> Tasks { get; set; } = new List<TaskItem>();
}
