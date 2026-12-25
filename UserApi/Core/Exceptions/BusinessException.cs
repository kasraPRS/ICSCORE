using UserApi.Core.Errors;

namespace UserApi.Core.Exceptions;

public class BusinessException : Exception
{
    public string Code { get; }

    public BusinessException(ErrorDefinition error)
        : base(error.Message)
    {
        Code = error.Code;
    }

    public BusinessException(ErrorDefinition error, string detail)
        : base(detail)
    {
        Code = error.Code;
    }
}