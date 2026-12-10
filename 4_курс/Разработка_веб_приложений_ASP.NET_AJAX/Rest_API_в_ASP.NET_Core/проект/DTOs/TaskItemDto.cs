using TaskFlowApi.Enums;

namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO задачи (ответ API v1).
/// </summary>
public class TaskItemDto
{
    /// <summary>Идентификатор.</summary>
    public int Id { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>Статус.</summary>
    public TaskItemStatus Status { get; set; }

    /// <summary>Идентификатор проекта.</summary>
    public int ProjectId { get; set; }

    /// <summary>Идентификатор исполнителя.</summary>
    public int? AssignedToId { get; set; }

    /// <summary>Имя исполнителя.</summary>
    public string? AssignedToUsername { get; set; }

    /// <summary>Срок выполнения.</summary>
    public DateTime? DueDate { get; set; }

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }
}
