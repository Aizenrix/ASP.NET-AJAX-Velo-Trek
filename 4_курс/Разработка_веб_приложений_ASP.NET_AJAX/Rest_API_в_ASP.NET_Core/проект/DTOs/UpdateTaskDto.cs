using System.ComponentModel.DataAnnotations;
using TaskFlowApi.Enums;
using TaskFlowApi.Validation;

namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO обновления задачи (API v1). Status обязателен.
/// </summary>
public class UpdateTaskDto
{
    /// <summary>Заголовок (минимум 5 символов).</summary>
    [Required]
    [MinLength(5)]
    public string Title { get; set; } = string.Empty;

    /// <summary>Описание.</summary>
    public string? Description { get; set; }

    /// <summary>Статус (обязателен при полной замене).</summary>
    [Required]
    public TaskItemStatus? Status { get; set; }

    /// <summary>Идентификатор исполнителя.</summary>
    public int? AssignedToId { get; set; }

    /// <summary>Срок выполнения (если указан — в будущем).</summary>
    [FutureDate]
    public DateTime? DueDate { get; set; }
}
