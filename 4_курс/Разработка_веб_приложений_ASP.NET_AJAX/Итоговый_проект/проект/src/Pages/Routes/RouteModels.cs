using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Pages.Shared;
using VeloTracker.Security;

namespace VeloTracker.Pages.Routes;

public sealed class IndexModel(Queries queries, RouteService routes, IAuthorizationService authorization) : PageModel
{
    [BindProperty(Name = "Filter", SupportsGet = true)] public RouteFilter Filter { get; set; } = new();
    public List<CycleRoute> Routes { get; private set; } = [];
    public bool HasNext { get; private set; }
    public HashSet<int> Editable { get; } = [];
    public HashSet<int> Deletable { get; } = [];

    public async Task OnGetAsync()
    {
        if (!ModelState.IsValid) return;
        var items = await queries.FilterRoutes(Filter).ToListAsync();
        HasNext = items.Count > Queries.PageSize;
        Routes = items.Take(Queries.PageSize).ToList();
        if (User.Identity?.IsAuthenticated != true) return;
        foreach (var route in Routes)
        {
            if ((await authorization.AuthorizeAsync(User, route, Access.EditRoute)).Succeeded) Editable.Add(route.Id);
            if ((await authorization.AuthorizeAsync(User, route, Access.DeleteRoute)).Succeeded) Deletable.Add(route.Id);
        }
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        try { await routes.Delete(id, User); }
        catch (DomainException ex) when (ex.Status == 403) { return Forbid(); }
        TempData["Message"] = "Маршрут удалён.";
        return RedirectToPage();
    }
}

public sealed class DetailsModel(AppDb db, Queries queries, RouteService routes, IAuthorizationService authorization) : PageModel
{
    public CycleRoute RouteItem { get; private set; } = null!;
    public List<Ride> Rides { get; private set; } = [];
    public DiscussionView Discussion { get; private set; } = null!;
    public bool CanEdit { get; private set; }
    public bool Liked { get; private set; }
    public int LikesCount { get; private set; }

    public async Task<IActionResult> OnGetAsync(int id)
    {
        var route = await queries.FindRoute(id);
        if (route is null || !User.CanSee(route)) return NotFound();
        RouteItem = route;
        CanEdit = (await authorization.AuthorizeAsync(User, route, Access.EditRoute)).Succeeded;
        LikesCount = await db.Likes.CountAsync(x => x.RouteId == id);
        Liked = await db.Likes.AnyAsync(x => x.RouteId == id && x.UserId == User.UserId());
        Rides = await Queries.RideGraph(db.Rides.Where(x => x.RouteId == id && x.Status == RideStatus.Planned && x.StartAt > DateTime.UtcNow))
            .OrderBy(x => x.StartAt).Take(6).ToListAsync();
        Discussion = new(id, null, await queries.Comments(id, null, null, Queries.CommentPageSize + 1));
        return Page();
    }

    public async Task<IActionResult> OnPostDeleteAsync(int id)
    {
        if (User.Identity?.IsAuthenticated != true) return Challenge();
        try { await routes.Delete(id, User); }
        catch (DomainException ex) when (ex.Status == 403) { return Forbid(); }
        TempData["Message"] = "Маршрут удалён.";
        return RedirectToPage("./MyRoutes");
    }
}

[Authorize]
public sealed class FormModel(Queries queries, RouteService routes, IAuthorizationService authorization) : PageModel
{
    [BindProperty] public CreateRouteDto Input { get; set; } = new();
    public bool Editing { get; private set; }

    public async Task<IActionResult> OnGetAsync([FromRoute] int? id)
    {
        Editing = id.HasValue;
        if (id is null) return Page();
        var route = await queries.FindRoute(id.Value);
        if (route is null) return NotFound();
        if (!(await authorization.AuthorizeAsync(User, route, Access.EditRoute)).Succeeded) return Forbid();
        Input = new CreateRouteDto
        {
            Title = route.Title, Description = route.Description, StartPoint = route.StartPoint, EndPoint = route.EndPoint,
            DistanceKm = route.DistanceKm, Difficulty = route.Difficulty, SurfaceType = route.SurfaceType,
            TrackUrl = route.TrackUrl, IsPublished = route.IsPublished
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromRoute] int? id)
    {
        Editing = id.HasValue;
        if (!ModelState.IsValid && id is { } routeId)
        {
            var route = await queries.FindRoute(routeId);
            if (route is null) return NotFound();
            if (!(await authorization.AuthorizeAsync(User, route, Access.EditRoute)).Succeeded) return Forbid();
        }
        if (!ModelState.IsValid) return Page();
        try
        {
            var route = id is { } key ? await routes.Update(key, Input, User) : await routes.Create(Input, User);
            TempData["Message"] = Editing ? "Маршрут сохранён." : "Маршрут создан.";
            return RedirectToPage("./Details", new { id = route.Id });
        }
        catch (DomainException ex) when (ex.Status is 400 or 409)
        {
            ModelState.AddModelError("", ex.Message);
            return Page();
        }
        catch (DomainException ex) when (ex.Status == 403)
        {
            return Forbid();
        }
    }
}

[Authorize]
public sealed class MyRoutesModel(AppDb db) : PageModel
{
    public List<CycleRoute> Routes { get; private set; } = [];

    public async Task OnGetAsync() => Routes = await db.Routes.Where(x => x.AuthorId == User.UserId() && !x.IsDeleted)
        .OrderByDescending(x => x.CreatedAt).ToListAsync();
}
