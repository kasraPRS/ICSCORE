using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using UserApi.Core.Models.DTOs;

namespace UserApi.Configuration;

public sealed class ApiSchemaExamplesFilter : ISchemaFilter
{
    public void Apply(OpenApiSchema schema, SchemaFilterContext context)
    {
        schema.Example = context.Type switch
        {
            var type when type == typeof(UpsertCardRequestDto) => new OpenApiObject
            {
                ["cardNumber"] = new OpenApiString("6037991234567890"),
                ["expirationDate"] = new OpenApiString("12/30")
            },
            var type when type == typeof(CreateContactRequestDto) ||
                              type == typeof(UpdateContactRequestDto) => new OpenApiObject
            {
                ["name"] = new OpenApiString("علی رضایی"),
                ["phone"] = new OpenApiString("09120000000"),
                ["email"] = new OpenApiString("ali@example.com"),
                ["destinationCardNumber"] = new OpenApiString("6037991234567890")
            },
            var type when type == typeof(SendNotificationRequestDto) => new OpenApiObject
            {
                ["userId"] = new OpenApiString("customer-user-id"),
                ["message"] = new OpenApiString("سفارش شما آماده ارسال است.")
            },
            _ => schema.Example
        };
    }
}
