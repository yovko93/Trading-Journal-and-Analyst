using Microsoft.AspNetCore.Identity;

namespace TradingCoach.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser()
    {
        Id = Guid.NewGuid();
        CreatedAt = DateTimeOffset.UtcNow;
    }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastLoginAt { get; private set; }

    public void RecordLogin(DateTimeOffset loggedInAt) => LastLoginAt = loggedInAt.ToUniversalTime();
}
