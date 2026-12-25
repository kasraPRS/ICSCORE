namespace UserApi.Core.Exceptions;

public class FulfillmentException : Exception
{
    public string? Status { get; }

    public FulfillmentException(string message, string? status = null)
        : base(message)
    {
        Status = status;
    }
}