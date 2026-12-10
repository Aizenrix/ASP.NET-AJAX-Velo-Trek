using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowApi.Data;
using TaskFlowApi.DTOs;
using TaskFlowApi.Entities;
using TaskFlowApi.Mapping;

namespace TaskFlowApi.Controllers;

/// <summary>
/// Комментарии к задачам (вложенный ресурс).
/// </summary>
[ApiController]
[Produces("application/json")]
public class CommentsController : ControllerBase
{
    private readonly AppDbContext _db;

    public CommentsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Список комментариев задачи.
    /// </summary>
    /// <param name="taskId">Идентификатор задачи.</param>
    [HttpGet("api/tasks/{taskId:int}/comments")]
    [ProducesResponseType(typeof(IEnumerable<CommentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IEnumerable<CommentDto>>> GetByTask(int taskId, CancellationToken ct)
    {
        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId, ct);
        if (!taskExists)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = $"Task {taskId} not found."
            });
        }

        var comments = await _db.Comments
            .Include(c => c.Author)
            .Where(c => c.TaskItemId == taskId)
            .AsNoTracking()
            .ToListAsync(ct);

        return Ok(comments.Select(c => c.ToDto()));
    }

    /// <summary>
    /// Добавить комментарий к задаче.
    /// </summary>
    /// <param name="taskId">Идентификатор задачи.</param>
    /// <param name="dto">Текст и автор.</param>
    [HttpPost("api/tasks/{taskId:int}/comments")]
    [ProducesResponseType(typeof(CommentDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CommentDto>> Create(int taskId, [FromBody] CreateCommentDto dto, CancellationToken ct)
    {
        var taskExists = await _db.Tasks.AnyAsync(t => t.Id == taskId, ct);
        if (!taskExists)
        {
            return NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Not Found",
                Detail = $"Task {taskId} not found."
            });
        }

        var author = await _db.Users.FindAsync([dto.AuthorId], ct);
        if (author is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = $"Author {dto.AuthorId} not found."
            });
        }

        var entity = new Comment
        {
            TaskItemId = taskId,
            AuthorId = dto.AuthorId,
            Content = dto.Content,
            CreatedAt = DateTime.UtcNow
        };

        _db.Comments.Add(entity);
        await _db.SaveChangesAsync(ct);

        entity.Author = author;
        var result = entity.ToDto();
        return CreatedAtAction(nameof(GetByTask), new { taskId }, result);
    }

    /// <summary>
    /// Удалить комментарий.
    /// </summary>
    /// <param name="id">Идентификатор комментария.</param>
    [HttpDelete("api/comments/{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Comments.FindAsync([id], ct);
        if (entity is null)
            return NotFound();

        _db.Comments.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
