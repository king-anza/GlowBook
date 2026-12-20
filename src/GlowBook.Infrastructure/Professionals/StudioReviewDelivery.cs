using GlowBook.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace GlowBook.Infrastructure.Professionals;

internal static class StudioReviewDelivery
{
    internal const string AdminEvent = "StudioReviewAdminAlert";
    internal const string EventPrefix = "StudioReview";
    internal static bool EmailEnabled(IConfiguration config) =>
        bool.TryParse(config["StudioReview:EmailEnabled"], out var enabled) && enabled;
    internal static Guid? ReviewerId(IConfiguration config) =>
        Guid.TryParse(config["StudioReview:ReviewerUserId"], out var id) && id != Guid.Empty ? id : null;

    internal static Task<bool> IsVerifiedAdminAsync(GlowBookDbContext db, Guid recipientId, CancellationToken ct) =>
        (from user in db.Users
         join membership in db.UserRoles on user.Id equals membership.UserId
         join role in db.Roles on membership.RoleId equals role.Id
         where user.Id == recipientId && user.EmailConfirmed && user.AccountStatus == "Active"
             && role.NormalizedName == "ADMIN"
         select user.Id).AnyAsync(ct);
}
