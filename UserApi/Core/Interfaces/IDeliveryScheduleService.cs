using UserApi.Core.Domain.Delivery.Entities;
using UserApi.Core.Models.DTOs.Delivery;
using UserApi.Services;

namespace UserApi.Core.Interfaces;

public interface IDeliveryScheduleService
{
    Task<ServiceResponse<DeliveryPlanningPolicyDto>> GetPolicyAsync(CancellationToken ct = default);
    Task<ServiceResponse<IReadOnlyList<DeliveryDateDto>>> GetAvailableDatesAsync(CancellationToken ct = default);
    Task<ServiceResponse<IReadOnlyList<DeliverySlotDto>>> GetAvailableSlotsForDateAsync(
        string date,
        CancellationToken ct = default);
    Task<ServiceResponse<DeliveryScheduleDto>> BuildDefaultPreviewAsync(
        string startDate,
        string? time,
        int? intervalDays,
        int? count,
        CancellationToken ct = default);
    Task<ServiceResponse<DeliveryScheduleDto>> ValidateScheduleAsync(
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct = default);
    Task<OrderDeliverySchedule> AttachScheduleToOrderAsync(
        int customerOrderId,
        ValidateDeliveryScheduleRequestDto request,
        CancellationToken ct = default);
}
