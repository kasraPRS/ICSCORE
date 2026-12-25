namespace UserApi.Integration.Messaging;

public static class RabbitMqRoutingKeys
{
    public const string Exchange = "icscore.integration";

    public const string OperationalAssignmentReady =
        "icscore.operational-assignment.ready";

    public const string DeviceSnapshotReady =
        "icscore.device-snapshot.ready";

    public const string OperationalAssignmentRetired =
        "icscore.operational-assignment.retired";
}