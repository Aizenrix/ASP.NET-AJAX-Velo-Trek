using VeloTracker.Features;

namespace VeloTracker.Pages.Shared;

public sealed record DiscussionView(int RouteId, int? RideId, List<CommentDto> Comments);
