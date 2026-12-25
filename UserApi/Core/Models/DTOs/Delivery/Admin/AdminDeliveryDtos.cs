namespace UserApi.Core.Models.DTOs.Delivery.Admin;

public class AdminDeliveryPolicyDto
{
    public int Id { get; set; }
    public int MinLeadTimeDays { get; set; }
    public int MaxPlanningHorizonDays { get; set; }
    public int DefaultPreviewSlotCount { get; set; }
    public int DefaultIntervalDays { get; set; }
    public string DefaultDeliveryTime { get; set; } = "";
    public int ReservationHoldMinutes { get; set; }
    public bool IsActive { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class UpdateDeliveryPolicyRequestDto
{
    public int MinLeadTimeDays { get; set; }
    public int MaxPlanningHorizonDays { get; set; }
    public int DefaultPreviewSlotCount { get; set; }
    public int DefaultIntervalDays { get; set; }
    public string DefaultDeliveryTime { get; set; } = "";
    public int ReservationHoldMinutes { get; set; }
    public bool IsActive { get; set; }
}

public class AdminTimeWindowDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public int Capacity { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateTimeWindowRequestDto
{
    public string Name { get; set; } = "";
    public string? NameEn { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public int Capacity { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UpdateTimeWindowRequestDto : CreateTimeWindowRequestDto;

public class AdminDaySlotDto
{
    public int Id { get; set; }
    public string Date { get; set; } = "";
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public int? TimeWindowId { get; set; }
    public string? TimeWindowName { get; set; }
    public int MaxCapacity { get; set; }
    public int ReservedCount { get; set; }
    public int AvailableCapacity { get; set; }
    public bool IsClosed { get; set; }
    public bool IsBlackout { get; set; }
}

public class ChangeSlotCapacityRequestDto
{
    public int Capacity { get; set; }
}

public class AdminBlackoutDateDto
{
    public int Id { get; set; }
    public string Date { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsRecurringYearly { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateBlackoutDateRequestDto
{
    public string Date { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public bool IsRecurringYearly { get; set; }
}

public class UpdateBlackoutDateRequestDto : CreateBlackoutDateRequestDto;

public class AdminReservationDto
{
    public int ReservationId { get; set; }
    public string Status { get; set; } = "";
    public int SlotId { get; set; }
    public string SlotDate { get; set; } = "";
    public string SlotStartTime { get; set; } = "";
    public string SlotEndTime { get; set; } = "";
    public int? TimeWindowId { get; set; }
    public string? TimeWindowName { get; set; }
    public int? OrderId { get; set; }
    public string? CustomerUserId { get; set; }
    public string? CustomerEmail { get; set; }
    public string? ReceiverName { get; set; }
    public string? ReceiverLastName { get; set; }
    public string? ReceiverCellNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ConfirmedAt { get; set; }
    public DateTime? HoldExpiresAt { get; set; }
}

public class AdminSlotFilterDto
{
    public string? Date { get; set; }
    public string? FromDate { get; set; }
    public string? ToDate { get; set; }
    public int? TimeWindowId { get; set; }
    public bool? IsClosed { get; set; }
}

public class AdminReservationFilterDto
{
    public string? Date { get; set; }
    public int? SlotId { get; set; }
    public int? OrderId { get; set; }
    public string? ReservationStatus { get; set; }
}
