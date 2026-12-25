using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.Interfaces.Inventory;

namespace UserApi.Services.Inventory;

public sealed class InventoryReservationExpirationJob
{
    private readonly IInventoryReservationService _reservations;
    private readonly InventoryReservationOptions _options;
    private readonly ILogger<InventoryReservationExpirationJob> _logger;

    public InventoryReservationExpirationJob(
        IInventoryReservationService reservations,
        IOptions<InventoryReservationOptions> options,
        ILogger<InventoryReservationExpirationJob> logger)
    {
        _reservations = reservations;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ReleaseExpiredReservationsAsync(CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation("ExpirationJobSkipped InventoryReservation disabled");
            return;
        }

        _logger.LogInformation("ExpirationJobStarted BatchSize={BatchSize}", _options.ExpirationBatchSize);
        var released = await _reservations.ReleaseExpiredBatchAsync(_options.ExpirationBatchSize, ct);
        _logger.LogInformation("ExpirationJobCompleted Released={Released}", released);
    }
}
