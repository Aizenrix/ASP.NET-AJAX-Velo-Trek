using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowApi.Data;
using TaskFlowApi.DTOs;
using TaskFlowApi.Mapping;

namespace TaskFlowApi.Controllers;

/// <summary>
/// CRUD для задач (API v1, deprecated).
/// </summary>
[ApiController]
[ApiVersion("1.0", Deprecated = true)]
[Route("api/v{version:apiVersion}/tasks")]
[Produces("application/json")]
public class TasksController : ControllerBase
{
    private readonly AppDbContext _db;

    public TasksController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Список всех задач.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<TaskItemDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<TaskItemDto>>> GetAll(CancellationToken ct)
    {
        var tasks = await _db.Tasks
            .Include(t => t.AssignedTo)
            .AsNoTracking()
            .ToListAsync(ct);

        return Ok(tasks.Select(t => t.ToDto()));
    }

    /// <summary>
    /// Получить задачу по ID.
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TaskItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskItemDto>> GetById(int id, CancellationToken ct)
    {
        var task = await _db.Tasks
            .Include(t => t.AssignedTo)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (task is null)
            return NotFound();

        return Ok(task.ToDto());
    }

    /// <summary>
    /// Создать задачу. Status по умолчанию — ToDo.
    /// </summary>
    /// <param name="dto">Данные задачи.</param>
    [HttpPost]
    [ProducesResponseType(typeof(TaskItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<TaskItemDto>> Create([FromBody] CreateTaskDto dto, CancellationToken ct)
    {
        var projectExists = await _db.Projects.AnyAsync(p => p.Id == dto.ProjectId, ct);
        if (!projectExists)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = $"Project {dto.ProjectId} not found."
            });
        }

        var entity = dto.ToEntity();
        _db.Tasks.Add(entity);
        await _db.SaveChangesAsync(ct);

        await _db.Entry(entity).Reference(t => t.AssignedTo).LoadAsync(ct);
        var result = entity.ToDto();
        return CreatedAtAction(nameof(GetById), new { id = entity.Id, version = "1.0" }, result);
    }

    /// <summary>
    /// Обновить задачу целиком. Status обязателен.
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    /// <param name="dto">Новые данные.</param>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTaskDto dto, CancellationToken ct)
    {
        if (dto.Status is null)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = "Status is required for PUT."
            });
        }

        var entity = await _db.Tasks.FindAsync([id], ct);
        if (entity is null)
            return NotFound();

        entity.ApplyUpdate(dto);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Удалить задачу.
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Tasks.FindAsync([id], ct);
        if (entity is null)
            return NotFound();

        _db.Tasks.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
