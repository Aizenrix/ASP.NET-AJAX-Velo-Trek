using Asp.Versioning;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowApi.Data;
using TaskFlowApi.DTOs;
using TaskFlowApi.Enums;
using TaskFlowApi.Exceptions;
using TaskFlowApi.Mapping;

namespace TaskFlowApi.Controllers;

/// <summary>
/// CRUD для задач (API v2): Priority, пагинация, идемпотентность.
/// </summary>
[ApiController]
[ApiVersion("2.0")]
[Route("api/v{version:apiVersion}/tasks")]
[Produces("application/json")]
public class TasksV2Controller : ControllerBase
{
    private readonly AppDbContext _db;

    public TasksV2Controller(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Список задач с пагинацией, фильтрацией и сортировкой.
    /// </summary>
    /// <param name="page">Номер страницы (по умолчанию 1).</param>
    /// <param name="pageSize">Размер страницы (по умолчанию 10, максимум 50).</param>
    /// <param name="status">Фильтр по статусу (ToDo, InProgress, Done).</param>
    /// <param name="priority">Фильтр по приоритету (Low, Medium, High).</param>
    /// <param name="sortBy">Поле сортировки (title, dueDate, createdAt).</param>
    /// <param name="sortDir">Направление (asc, desc).</param>
    /// <param name="search">Поиск по Title (содержит).</param>
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<TaskItemV2Dto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<TaskItemV2Dto>>> GetAll(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? status = null,
        [FromQuery] string? priority = null,
        [FromQuery] string? sortBy = null,
        [FromQuery] string? sortDir = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default)
    {
        if (page < 1)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = "page must be >= 1."
            });
        }

        if (pageSize > 50)
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Bad Request",
                Detail = "pageSize must not exceed 50."
            });
        }

        if (pageSize < 1)
            pageSize = 10;

        var query = _db.Tasks.Include(t => t.AssignedTo).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<TaskItemStatus>(status, ignoreCase: true, out var statusEnum))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Bad Request",
                    Detail = $"Unknown status: {status}"
                });
            }
            query = query.Where(t => t.Status == statusEnum);
        }

        if (!string.IsNullOrWhiteSpace(priority))
        {
            if (!Enum.TryParse<TaskPriority>(priority, ignoreCase: true, out var priorityEnum))
            {
                return BadRequest(new ProblemDetails
                {
                    Status = StatusCodes.Status400BadRequest,
                    Title = "Bad Request",
                    Detail = $"Unknown priority: {priority}"
                });
            }
            query = query.Where(t => t.Priority == priorityEnum);
        }

        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(t => t.Title.Contains(search));

        var desc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        query = (sortBy?.ToLowerInvariant()) switch
        {
            "title" => desc ? query.OrderByDescending(t => t.Title) : query.OrderBy(t => t.Title),
            "duedate" => desc ? query.OrderByDescending(t => t.DueDate) : query.OrderBy(t => t.DueDate),
            "createdat" => desc ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
            _ => query.OrderBy(t => t.Id)
        };

        var total = await query.CountAsync(ct);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return Ok(new PagedResult<TaskItemV2Dto>
        {
            Items = items.Select(t => t.ToV2Dto()).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        });
    }

    /// <summary>
    /// Получить задачу по ID (v2: Priority, без Description).
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(TaskItemV2Dto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TaskItemV2Dto>> GetById(int id, CancellationToken ct)
    {
        var task = await _db.Tasks
            .Include(t => t.AssignedTo)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (task is null)
            throw new NotFoundException($"Задача с id={id} не найдена");

        return Ok(task.ToV2Dto());
    }

    /// <summary>
    /// Создать задачу (требует заголовок X-Idempotency-Key).
    /// </summary>
    /// <param name="dto">Данные задачи.</param>
    [HttpPost]
    [ProducesResponseType(typeof(TaskItemV2Dto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<TaskItemV2Dto>> Create([FromBody] CreateTaskV2Dto dto, CancellationToken ct)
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
        var result = entity.ToV2Dto();
        return CreatedAtAction(nameof(GetById), new { id = entity.Id, version = "2.0" }, result);
    }

    /// <summary>
    /// Обновить задачу целиком.
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    /// <param name="dto">Новые данные.</param>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateTaskV2Dto dto, CancellationToken ct)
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
            throw new NotFoundException($"Задача с id={id} не найдена");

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
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Tasks.FindAsync([id], ct);
        if (entity is null)
            throw new NotFoundException($"Задача с id={id} не найдена");

        _db.Tasks.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Изменить статус задачи. Нельзя завершить без комментариев.
    /// </summary>
    /// <param name="id">Идентификатор задачи.</param>
    /// <param name="dto">Новый статус.</param>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(typeof(TaskItemV2Dto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<TaskItemV2Dto>> UpdateStatus(
        int id,
        [FromBody] UpdateTaskStatusDto dto,
        CancellationToken ct)
    {
        var entity = await _db.Tasks
            .Include(t => t.Comments)
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == id, ct);

        if (entity is null)
            throw new NotFoundException($"Задача с id={id} не найдена");

        if (dto.Status == TaskItemStatus.Done && entity.Comments.Count == 0)
            throw new BusinessRuleException("Нельзя завершить задачу без комментариев");

        entity.Status = dto.Status;
        await _db.SaveChangesAsync(ct);
        return Ok(entity.ToV2Dto());
    }
}
