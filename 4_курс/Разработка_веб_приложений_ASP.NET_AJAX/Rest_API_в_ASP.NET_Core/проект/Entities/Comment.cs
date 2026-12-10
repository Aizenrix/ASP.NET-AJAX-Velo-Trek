namespace TaskFlowApi.Entities;

/// <summary>
/// Комментарий к задаче.
/// </summary>
public class Comment
{
    /// <summary>Идентификатор комментария.</summary>
    public int Id { get; set; }

    /// <summary>Идентификатор задачи.</summary>
    public int TaskItemId { get; set; }

    /// <summary>Идентификатор автора.</summary>
    public int AuthorId { get; set; }

    /// <summary>Текст комментария.</summary>
    public string Content { get; set; } = string.Empty;

    /// <summary>Дата создания.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>Задача.</summary>
    public TaskItem? TaskItem { get; set; }

    /// <summary>Автор.</summary>
    public AppUser? Author { get; set; }
}
