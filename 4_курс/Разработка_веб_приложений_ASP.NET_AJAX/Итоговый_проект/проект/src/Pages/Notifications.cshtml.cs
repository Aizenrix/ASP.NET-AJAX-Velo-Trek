using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VeloTracker.Features;
using VeloTracker.Security;

namespace VeloTracker.Pages;

[Authorize]
public sealed class NotificationsModel(Queries queries) : PageModel
{
    public List<NotificationDto> Items { get; private set; } = [];

    public async Task OnGetAsync() => Items = await queries.Notifications(User.UserId());
}
