namespace TaskFlowApi.DTOs;

/// <summary>
/// DTO комментария.
/// </summary>
public class CommentDto
{
    /// <summary>Идентификатор.</summary>
    public int Id { get; set; }

    /// <summary>Идентификатор задачи.</summary>
    public int TaskItemId { get; set; }

    /// <summary>Имя автора.</summary>
    public string AuthorUsername { get; set; } = string.Empty;

    /// <summary>Текст.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }
}
