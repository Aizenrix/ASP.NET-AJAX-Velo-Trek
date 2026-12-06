using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeloTracker.Features;
using VeloTracker.Security;

namespace VeloTracker.Controllers;

[ApiController, ApiExplorerSettings(IgnoreApi = true), Route("web"), Authorize, AutoValidateAntiforgeryToken]
public sealed class WebActionsController(Queries queries, RideService rides, SocialService social) : ControllerBase
{
    [HttpPost("routes/{id:int}/like")]
    public Task<object> Like(int id) => social.ToggleLike(id, User);

    [HttpGet("rides/{id:int}"), AllowAnonymous]
    public async Task<ActionResult<RideDetailsDto>> RideState(int id)
    {
        var ride = await queries.FindRide(id);
        if (ride is null || !User.CanSee(ride)) return NotFound();
        return Queries.RideDetails(ride);
    }

    [HttpPost("rides/{id:int}/join")]
    public Task<RideDetailsDto> Join(int id) => rides.ChangeParticipation(id, User, true);

    [HttpDelete("rides/{id:int}/join")]
    public Task<RideDetailsDto> Leave(int id) => rides.ChangeParticipation(id, User, false);

    [HttpGet("routes/{id:int}/comments"), AllowAnonymous]
    public async Task<object> Comments(int id, [FromQuery] int? rideId, [FromQuery] int? beforeId)
    {
        await social.CheckDiscussion(id, rideId, User);
        var comments = await queries.Comments(id, rideId, beforeId, Queries.CommentPageSize + 1);
        return new { items = comments.Take(Queries.CommentPageSize), hasMore = comments.Count > Queries.CommentPageSize };
    }

    [HttpPost("routes/{id:int}/comments")]
    public Task<CommentDto> Comment(int id, [FromQuery] int? rideId, CommentInput input) => social.AddComment(id, rideId, input, User);

    [HttpDelete("comments/{id:int}")]
    public async Task<IActionResult> DeleteComment(int id)
    {
        await social.DeleteComment(id, User);
        return NoContent();
    }

    [HttpGet("notifications")]
    public Task<List<NotificationDto>> Notifications() => queries.Notifications(User.UserId());

    [HttpPut("notifications/{id:int}/read")]
    public Task<NotificationDto> Read(int id) => social.ReadNotice(id, User);
}
