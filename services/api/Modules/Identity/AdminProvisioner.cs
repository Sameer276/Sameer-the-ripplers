using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Identity;

public sealed class AdminProvisioner(RipplersDbContext db, UserManager<ApplicationUser> users)
{
    public async Task ProvisionFirstAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        InputValidation.Validate(new LoginRequest(email, password));
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(547190221602)", cancellationToken);
        if ((await users.GetUsersInRoleAsync("Admin")).Count != 0)
            throw new DomainException(409, "An administrator already exists. Offline first-admin provisioning is closed.");
        if (await users.FindByEmailAsync(email.Trim()) is not null)
            throw new DomainException(409, "Provisioning never promotes an existing account. Use a new staff identity.");
        var user = new ApplicationUser { Id = Guid.NewGuid(), UserName = email.Trim(), Email = email.Trim(), Kind = AccountKind.Staff };
        AuthEndpoints.EnsureIdentity(await users.CreateAsync(user, password));
        AuthEndpoints.EnsureIdentity(await users.AddToRoleAsync(user, "Admin"));
        AuthEndpoints.AddAudit(db, user.Id, "Identity.FirstAdminProvisioned");
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
