using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TaskFlowApi.Data;
using TaskFlowApi.DTOs;
using TaskFlowApi.Mapping;

namespace TaskFlowApi.Controllers;

/// <summary>
/// CRUD для проектов.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class ProjectsController : ControllerBase
{
    private readonly AppDbContext _db;

    public ProjectsController(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Список всех проектов.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<ProjectDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IEnumerable<ProjectDto>>> GetAll(CancellationToken ct)
    {
        var projects = await _db.Projects
            .Select(p => new ProjectDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CreatedAt = p.CreatedAt,
                TaskCount = p.Tasks.Count
            })
            .ToListAsync(ct);

        return Ok(projects);
    }

    /// <summary>
    /// Получить проект по ID.
    /// </summary>
    /// <param name="id">Идентификатор проекта.</param>
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProjectDto>> GetById(int id, CancellationToken ct)
    {
        var project = await _db.Projects
            .Where(p => p.Id == id)
            .Select(p => new ProjectDto
            {
                Id = p.Id,
                Name = p.Name,
                Description = p.Description,
                CreatedAt = p.CreatedAt,
                TaskCount = p.Tasks.Count
            })
            .FirstOrDefaultAsync(ct);

        if (project is null)
            return NotFound();

        return Ok(project);
    }

    /// <summary>
    /// Создать проект.
    /// </summary>
    /// <param name="dto">Данные проекта.</param>
    [HttpPost]
    [ProducesResponseType(typeof(ProjectDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ProjectDto>> Create([FromBody] CreateProjectDto dto, CancellationToken ct)
    {
        var entity = dto.ToEntity();
        _db.Projects.Add(entity);
        await _db.SaveChangesAsync(ct);

        var result = entity.ToDto(0);
        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, result);
    }

    /// <summary>
    /// Обновить проект целиком.
    /// </summary>
    /// <param name="id">Идентификатор проекта.</param>
    /// <param name="dto">Новые данные.</param>
    [HttpPut("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateProjectDto dto, CancellationToken ct)
    {
        var entity = await _db.Projects.FindAsync([id], ct);
        if (entity is null)
            return NotFound();

        entity.ApplyUpdate(dto);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>
    /// Удалить проект (каскадно удаляются задачи и комментарии).
    /// </summary>
    /// <param name="id">Идентификатор проекта.</param>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var entity = await _db.Projects.FindAsync([id], ct);
        if (entity is null)
            return NotFound();

        _db.Projects.Remove(entity);
        await _db.SaveChangesAsync(ct);
        return NoContent();
    }
}
