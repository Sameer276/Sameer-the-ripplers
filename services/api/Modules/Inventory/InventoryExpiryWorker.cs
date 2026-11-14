using Microsoft.EntityFrameworkCore;
using TheRipplers.Api.Domain;
using TheRipplers.Api.Infrastructure;

namespace TheRipplers.Api.Modules.Inventory;

public sealed class InventoryExpiryWorker(IServiceScopeFactory scopes, TimeProvider clock, IConfiguration config, ILogger<InventoryExpiryWorker> logger) : BackgroundService
{
    public async Task<int> ProcessBatchAsync(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RipplersDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<InventoryService>();
        var ids = await db.InventoryReservations.AsNoTracking().Where(r => r.State == ReservationState.Active && r.ExpiresAt <= clock.GetUtcNow())
            .OrderBy(r => r.ExpiresAt).ThenBy(r => r.Id).Take(100).Select(r => r.Id).ToArrayAsync(ct);
        var processed = 0;
        foreach (var id in ids)
        {
            try { await service.ExpireAsync(id, ct); processed++; }
            catch (DomainException e) when (e.Status == 409) { /* A concurrent release/commit won; never apply twice. */ }
            catch (Exception e) when (!ct.IsCancellationRequested) { logger.LogWarning("Reservation {ReservationId} expiry failed ({ExceptionType}); retrying on a later batch.", id, e.GetType().Name); }
        }
        return processed;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromSeconds(Math.Clamp(config.GetValue("Inventory:ExpiryPollSeconds", 15), 1, 300));
        using var timer = new PeriodicTimer(interval, clock);
        do
        {
            try { await ProcessBatchAsync(stoppingToken); Operations.WorkerSucceeded("inventory-expiry"); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception e) { Operations.WorkerFailed("inventory-expiry"); logger.LogWarning("Inventory expiry batch failed ({ExceptionType}); persisted reservations will be retried.", e.GetType().Name); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
