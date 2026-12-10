using TaskFlowApi.Enums;

namespace TaskFlowApi.Entities;

/// <summary>
/// Задача.
/// </summary>
public class TaskItem
{
    /// <summary>Идентификатор задачи.</summary>
    public int Id { get; set; }

    /// <summary>Идентификатор проекта.</summary>
    public int ProjectId { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>Статус.</summary>
    public TaskItemStatus Status { get; set; }

    /// <summary>Приоритет (API v2).</summary>
    public TaskPriority Priority { get; set; } = TaskPriority.Medium;

    /// <summary>Идентификатор исполнителя.</summary>
    public int? AssignedToId { get; set; }

    /// <summary>Срок выполнения.</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Проект.</summary>
    public Project? Project { get; set; }

    /// <summary>Исполнитель.</summary>
    public AppUser? AssignedTo { get; set; }

    /// <summary>Комментарии.</summary>
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}
