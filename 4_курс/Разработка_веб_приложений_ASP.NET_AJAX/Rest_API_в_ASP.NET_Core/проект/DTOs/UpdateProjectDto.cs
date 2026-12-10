using System.ComponentModel.DataAnnotations;

namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO обновления проекта.
/// </summary>
public class UpdateProjectDto
{
    /// <summary>Название проекта (3–100 символов).</summary>
    [Required]
    [StringLength(100, MinimumLength = 3)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Описание проекта.</summary>
    public string? Description { get; set; }
}
