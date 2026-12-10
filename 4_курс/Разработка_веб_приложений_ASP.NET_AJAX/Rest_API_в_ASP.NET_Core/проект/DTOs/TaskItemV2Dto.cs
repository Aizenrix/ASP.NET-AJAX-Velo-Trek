using TaskFlowApi.Enums;

namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO задачи (ответ API v2): Priority вместо Description.
/// </summary>
public class TaskItemV2Dto
{
    /// <summary>Идентификатор.</summary>
    public int Id { get; set; }

    /// <summary>Заголовок.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Статус.</summary>
    public TaskItemStatus Status { get; set; }

    /// <summary>Приоритет.</summary>
    public TaskPriority Priority { get; set; }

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
