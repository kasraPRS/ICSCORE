
namespace UserApi.Core.Errors;

public sealed record ErrorDefinition(
    string Code,
    string Message
);