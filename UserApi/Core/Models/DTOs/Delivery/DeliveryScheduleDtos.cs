namespace UserApi.Core.Models.DTOs.Delivery;

public class DeliverySlotDto
{
    public string Id { get; set; } = "";
    public string Date { get; set; } = "";
    public string Time { get; set; } = "";
    public int AvailableCapacity { get; set; }
    public bool IsAvailable { get; set; }
}

public class DeliveryScheduleDto
{
    public string Mode { get; set; } = "default";
    public int IntervalDays { get; set; }
    public string StartDate { get; set; } = "";
    public List<DeliverySlotDto> Slots { get; set; } = new();
}

public class DeliveryDateDto
{
    public string Date { get; set; } = "";
    public int AvailableSlotCount { get; set; }
}

public class DeliveryPlanningPolicyDto
{
    public int MinLeadTimeDays { get; set; }
    public int MaxPlanningHorizonDays { get; set; }
    public int DefaultPreviewSlotCount { get; set; }
    public int DefaultIntervalDays { get; set; }
    public string DefaultDeliveryTime { get; set; } = "";
    public int ReservationHoldMinutes { get; set; }
}

public class DeliveryTimeWindowDto
{
    public int Id { get; set; }
    public string StartTime { get; set; } = "";
    public string EndTime { get; set; } = "";
    public string LabelFa { get; set; } = "";
    public string? LabelEn { get; set; }
    public int DefaultMaxCapacity { get; set; }
}

public class ValidateDeliveryScheduleRequestDto
{
    public string Mode { get; set; } = "default";
    public int IntervalDays { get; set; }
    public string StartDate { get; set; } = "";
    public List<DeliverySlotRequestDto> Slots { get; set; } = new();
}

public class DeliverySlotRequestDto
{
    public string Date { get; set; } = "";
    public string Time { get; set; } = "";
}
