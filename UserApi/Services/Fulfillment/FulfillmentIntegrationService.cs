using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UserApi.Configurations.Options;
using UserApi.Core.DTOs.Fulfillment;
using UserApi.Core.DTOs.Fulfillment.Requests;
using UserApi.Core.Errors;
using UserApi.Core.Exceptions;
using UserApi.Core.Interfaces.Orders;
using UserApi.Core.Models;
using UserApi.Core.Models.Orders;
using UserApi.Core.Services.Fulfillment;
using UserApi.Data;

namespace UserApi.Services.Fulfillment;

public class FulfillmentIntegrationService : IFulfillmentIntegrationService
{
    private readonly ApiDbContext _db;
    private readonly IFulfillmentClient _client;
    private readonly FulfillmentOptions _options;
    private readonly IOrderStateMachine _orderStateMachine;

    public FulfillmentIntegrationService(
        ApiDbContext db,
        IFulfillmentClient client,
        IOptions<FulfillmentOptions> options,
        IOrderStateMachine orderStateMachine)
    {
        _db = db;
        _client = client;
        _options = options.Value;
        _orderStateMachine = orderStateMachine;
    }

    public async Task<FulfillmentProductSyncResponseDto> SyncProductAsync(
        int productId,
        CancellationToken ct = default)
    {
        var product = await _db.Products
            .FirstOrDefaultAsync(x => x.ProductId == productId, ct);

        if (product is null)
            throw new BusinessException(OrderErrors.ProductNotFound);

        if (string.IsNullOrWhiteSpace(product.SKU))
            throw new BusinessException(
                FulfillmentErrors.ProductSyncFailed,
                "SKU محصول خالی است.");

        if (string.IsNullOrWhiteSpace(product.NameFa))
            throw new BusinessException(
                FulfillmentErrors.ProductSyncFailed,
                "نام فارسی محصول خالی است.");

        var request = new InsertGoodTypeRequestDto
        {
            GoodType = new GoodTypeInsertDto
            {
                Name = product.NameFa,
                ProductCode = product.SKU,
                Weight = product.NetWeightValue?.ToString("0") ?? "1000",
                Length = "10",
                Width = "10",
                Height = "10",
                ProductUrl = "",
                GoodCategoryId = _options.DefaultGoodCategoryId
            }
        };

        var response = await _client.InsertGoodTypeAsync(request, ct);

        if (!response.IsSuccess)
            throw new BusinessException(
                FulfillmentErrors.ProductSyncFailed,
                $"{response.Status} - {response.Message}");

        product.FulfillmentProductCode = response.GoodType?.ProductWarehouseCode;
        product.IsSyncedWithFulfillment = true;
        product.FulfillmentSyncedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);

        return new FulfillmentProductSyncResponseDto
        {
            ProductId = product.ProductId,
            ProductName = product.NameFa,
            ProductCode = product.SKU,
            FulfillmentProductCode = product.FulfillmentProductCode,
            IsSyncedWithFulfillment = product.IsSyncedWithFulfillment,
            FulfillmentSyncedAt = product.FulfillmentSyncedAt,
        };
    }

    public async Task<CustomerOrder> RefreshOrderStateAsync(
        int customerOrderId,
        CancellationToken ct = default)
    {
        var order = await _db.CustomerOrders
            .Include(x => x.Items)
            .FirstOrDefaultAsync(x => x.CustomerOrderId == customerOrderId, ct);

        if (order is null)
            throw new BusinessException(OrderErrors.NotFound);

        if (string.IsNullOrWhiteSpace(order.FulfillmentTrackingCode))
            throw new BusinessException(
                FulfillmentErrors.InvalidTrackingCode,
                $"OrderId={customerOrderId}");

        var response = await _client.GetOrderStateAsync(
            order.FulfillmentTrackingCode,
            ct);

        if (!response.IsSuccess)
        {
            if (response.Status == "78")
            {
                throw new BusinessException(
                    FulfillmentErrors.InvalidTrackingCode,
                    response.Message);
            }

            throw new BusinessException(
                FulfillmentErrors.StateSyncFailed,
                $"{response.Status} - {response.Message}");
        }

        if (response.State is not null)
        {
            await ApplyFulfillmentStateAsync(order, response.State.State, response.State.StatePersian, response.Message, ct);

            order.Courier = response.State.Courier;
            order.CourierPersian = response.State.CourierPersian;
            order.CourierTrackingCode = response.State.CourierTrackingCode;
            order.LastFulfillmentSyncAt = DateTime.UtcNow;
            order.FulfillmentLastMessage = response.Message;
            await _db.SaveChangesAsync(ct);
        }

        return order;
    }

    private async Task ApplyFulfillmentStateAsync(
        CustomerOrder order,
        string? state,
        string? statePersian,
        string? message,
        CancellationToken ct)
    {
        var normalized = state?.Trim().ToUpperInvariant();
        var trigger = normalized switch
        {
            "DELIVERED" => OrderTransitionTrigger.FulfillmentCompleted,
            "DELIVERING" => OrderTransitionTrigger.FulfillmentProcessing,
            "PROCESSING" => OrderTransitionTrigger.FulfillmentProcessing,
            "CANCELED" or "CANCELLED" or "FAILED" => OrderTransitionTrigger.FulfillmentFailed,
            _ => (OrderTransitionTrigger?)null
        };

        if (normalized == "PROCESSING" && order.Status == CustomerOrderStatus.Processing)
        {
            order.FulfillmentState = state;
            order.FulfillmentStatePersian = statePersian;
            return;
        }

        if (trigger is null)
        {
            order.FulfillmentState = state;
            order.FulfillmentStatePersian = statePersian;
            return;
        }

        try
        {
            await _orderStateMachine.TransitionAsync(
                order.CustomerOrderId,
                new OrderTransitionContext
                {
                    Trigger = trigger.Value,
                    ActorType = OrderActorType.FulfillmentSystem,
                    Reason = trigger == OrderTransitionTrigger.FulfillmentFailed ? message ?? "Fulfillment reported failure." : null,
                    ExternalReference = order.FulfillmentTrackingCode,
                    FailureCode = trigger == OrderTransitionTrigger.FulfillmentFailed ? normalized : null,
                    IdempotencyKey = $"order:{order.CustomerOrderId}:fulfillment:state:{normalized}:{order.FulfillmentTrackingCode}",
                    Metadata =
                    {
                        ["fulfillmentState"] = state,
                        ["fulfillmentStatePersian"] = statePersian
                    }
                },
                ct);
        }
        catch (BusinessException ex) when (ex.Code == OrderErrors.TransitionNotAllowed.Code)
        {
            order.FulfillmentState = state;
            order.FulfillmentStatePersian = statePersian;
        }
    }
}
