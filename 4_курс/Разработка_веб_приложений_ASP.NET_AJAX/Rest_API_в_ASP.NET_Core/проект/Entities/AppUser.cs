namespace TaskFlowApi.Entities;

/// <summary>
/// Пользователь приложения.
/// </summary>
public class AppUser
{
    /// <summary>Идентификатор пользователя.</summary>
    public int Id { get; set; }

    /// <summary>Имя пользователя.</summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>Email.</summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>Хэш пароля (не отдаётся в API).</summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Назначенные задачи.</summary>
    public ICollection<TaskItem> AssignedTasks { get; set; } = new List<TaskItem>();

    /// <summary>Комментарии автора.</summary>
    public ICollection<Comment> Comments { get; set; } = new List<Comment>();
}
