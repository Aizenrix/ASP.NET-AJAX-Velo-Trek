using TaskFlowApi.DTOs;
using TaskFlowApi.Entities;
using TaskFlowApi.Enums;

namespace TaskFlowApi.Mapping;

/// <summary>
/// Ручной маппинг Entity ↔ DTO.
/// </summary>
public static class MappingExtensions
{
    public static ProjectDto ToDto(this Project project, int? taskCount = null) => new()
    {
        Id = project.Id,
        Name = project.Name,
        Description = project.Description,
        CreatedAt = project.CreatedAt,
        TaskCount = taskCount ?? project.Tasks?.Count ?? 0
    };

    public static Project ToEntity(this CreateProjectDto dto) => new()
    {
        Name = dto.Name,
        Description = dto.Description,
        CreatedAt = DateTime.UtcNow
    };

    public static void ApplyUpdate(this Project project, UpdateProjectDto dto)
    {
        project.Name = dto.Name;
        project.Description = dto.Description;
    }

    public static TaskItemDto ToDto(this TaskItem task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Description = task.Description,
        Status = task.Status,
        ProjectId = task.ProjectId,
        AssignedToId = task.AssignedToId,
        AssignedToUsername = task.AssignedTo?.Username,
        DueDate = task.DueDate,
        CreatedAt = task.CreatedAt
    };

    public static TaskItemV2Dto ToV2Dto(this TaskItem task) => new()
    {
        Id = task.Id,
        Title = task.Title,
        Status = task.Status,
        Priority = task.Priority,
        ProjectId = task.ProjectId,
        AssignedToId = task.AssignedToId,
        AssignedToUsername = task.AssignedTo?.Username,
        DueDate = task.DueDate,
        CreatedAt = task.CreatedAt
    };

    public static TaskItem ToEntity(this CreateTaskDto dto) => new()
    {
        Title = dto.Title,
        Description = dto.Description,
        Status = dto.Status ?? TaskItemStatus.ToDo,
        ProjectId = dto.ProjectId,
        AssignedToId = dto.AssignedToId,
        DueDate = dto.DueDate,
        CreatedAt = DateTime.UtcNow,
        Priority = TaskPriority.Medium
    };

    public static TaskItem ToEntity(this CreateTaskV2Dto dto) => new()
    {
        Title = dto.Title,
        Status = dto.Status ?? TaskItemStatus.ToDo,
        Priority = dto.Priority ?? TaskPriority.Medium,
        ProjectId = dto.ProjectId,
        AssignedToId = dto.AssignedToId,
        DueDate = dto.DueDate,
        CreatedAt = DateTime.UtcNow
    };

    public static void ApplyUpdate(this TaskItem task, UpdateTaskDto dto)
    {
        task.Title = dto.Title;
        task.Description = dto.Description;
        task.Status = dto.Status!.Value;
        task.AssignedToId = dto.AssignedToId;
        task.DueDate = dto.DueDate;
    }

    public static void ApplyUpdate(this TaskItem task, UpdateTaskV2Dto dto)
    {
        task.Title = dto.Title;
        task.Status = dto.Status!.Value;
        task.Priority = dto.Priority!.Value;
        task.AssignedToId = dto.AssignedToId;
        task.DueDate = dto.DueDate;
    }

    public static CommentDto ToDto(this Comment comment) => new()
    {
        Id = comment.Id,
        TaskItemId = comment.TaskItemId,
        AuthorUsername = comment.Author?.Username ?? string.Empty,
        Content = comment.Content,
        CreatedAt = comment.CreatedAt
    };
}
