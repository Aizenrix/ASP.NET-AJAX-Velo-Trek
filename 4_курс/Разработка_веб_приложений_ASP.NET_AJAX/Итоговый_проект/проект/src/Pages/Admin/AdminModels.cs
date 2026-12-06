using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using VeloTracker.Data;
using VeloTracker.Features;
using VeloTracker.Hubs;

namespace VeloTracker.Pages.Admin;

[Authorize(Roles = "Admin")]
public sealed class IndexModel(AppDb db) : PageModel
{
    public int Users { get; private set; }
    public int Blocked { get; private set; }
    public int Routes { get; private set; }
    public int Rides { get; private set; }
    public int Comments { get; private set; }

    public async Task OnGetAsync()
    {
        Users = await db.Users.CountAsync();
        Blocked = await db.Users.CountAsync(x => x.IsBlocked);
        Routes = await db.Routes.CountAsync(x => !x.IsDeleted);
        Rides = await db.Rides.CountAsync();
        Comments = await db.Comments.CountAsync(x => !x.IsDeleted);
    }
}

[Authorize(Roles = "Admin")]
public sealed class UsersModel(UserManager<AppUser> users, HubConnections connections, AppDb db) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    public List<AppUser> Accounts { get; private set; } = [];
    public HashSet<string> Admins { get; private set; } = [];

    public async Task OnGetAsync()
    {
        var query = users.Users.AsQueryable();
        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            query = query.Where(x => x.FullName.Contains(term) || x.Email!.Contains(term));
        }
        Accounts = await query.OrderBy(x => x.FullName).ToListAsync();
        Admins = (await users.GetUsersInRoleAsync("Admin")).Select(x => x.Id).ToHashSet();
    }

    public async Task<IActionResult> OnPostBlockAsync(string id, bool blocked)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (await users.IsInRoleAsync(user, "Admin")) return Forbid();
        user.IsBlocked = blocked;
        var result = await users.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            TempData["Message"] = "Настройки аккаунта не удалось сохранить.";
            return RedirectToPage(new { Search });
        }
        await tx.CommitAsync();
        if (blocked) connections.Disconnect(id);
        TempData["Message"] = blocked ? "Пользователь заблокирован." : "Пользователь разблокирован.";
        return RedirectToPage(new { Search });
    }
}

[Authorize(Roles = "Admin")]
public sealed class RoutesModel(AppDb db, RouteService routes) : PageModel
{
    public List<CycleRoute> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await db.Routes.Include(x => x.Author).Where(x => !x.IsDeleted)
        .OrderByDescending(x => x.CreatedAt).ToListAsync();

    public async Task<IActionResult> OnPostModerateAsync(int id, bool hide)
    {
        await routes.Moderate(id, hide, User);
        TempData["Message"] = hide ? "Маршрут скрыт. Активные поездки по нему отменены." : "Ограничение снято.";
        return RedirectToPage();
    }
}

[Authorize(Roles = "Admin")]
public sealed class CommentsModel(Queries queries, SocialService social) : PageModel
{
    public List<Comment> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await queries.VisibleComments.Include(x => x.Author).Include(x => x.Route)
        .OrderByDescending(x => x.CreatedAt).ToListAsync();

    public async Task<IActionResult> OnPostRemoveAsync(int id)
    {
        await social.DeleteComment(id, User);
        TempData["Message"] = "Комментарий удалён.";
        return RedirectToPage();
    }
}

[Authorize(Roles = "Admin")]
public sealed class RidesModel(AppDb db) : PageModel
{
    public List<Ride> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await Queries.RideGraph(db.Rides).OrderByDescending(x => x.StartAt).ToListAsync();
}
