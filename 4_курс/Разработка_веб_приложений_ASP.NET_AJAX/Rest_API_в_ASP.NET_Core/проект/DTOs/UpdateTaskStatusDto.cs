using System.ComponentModel.DataAnnotations;
using TaskFlowApi.Enums;

namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO смены статуса задачи.
/// </summary>
public class UpdateTaskStatusDto
{
    /// <summary>Новый статус.</summary>
    [Required]
    public TaskItemStatus Status { get; set; }
}
