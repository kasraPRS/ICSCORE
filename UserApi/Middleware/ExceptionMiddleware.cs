using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using UserApi.Core.Exceptions;

namespace UserApi.Middlewares
{
    public class ExceptionMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<ExceptionMiddleware> _logger;
        private readonly IWebHostEnvironment _env;

        public ExceptionMiddleware(
            RequestDelegate next,
            ILogger<ExceptionMiddleware> logger,
            IWebHostEnvironment env)
        {
            _next = next;
            _logger = logger;
            _env = env;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (FulfillmentException ex)
            {
                await WriteErrorAsync(
                    context,
                    StatusCodes.Status502BadGateway,
                    "FULFILLMENT_ERROR",
                    ex.Message,
                    ex.Status);
            }
            catch (BusinessException ex)
            {
                await WriteErrorAsync(
                    context,
                    ResolveBusinessStatusCode(ex.Code),
                    ex.Code,
                    ex.Message);
            }
            catch (InvalidOperationException ex)
            {
                await WriteErrorAsync(
                    context,
                    StatusCodes.Status400BadRequest,
                    "BUSINESS_ERROR",
                    ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                await WriteErrorAsync(
                    context,
                    StatusCodes.Status401Unauthorized,
                    "UNAUTHORIZED",
                    ex.Message);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception");

                await WriteErrorAsync(
                    context,
                    StatusCodes.Status500InternalServerError,
                    "INTERNAL_SERVER_ERROR",
                    "خطای داخلی سرور رخ داده است.",
                    _env.IsDevelopment() ? ex.Message : null);
            }
        }

        private static async Task WriteErrorAsync(
            HttpContext context,
            int statusCode,
            string code,
            string message,
            string? detail = null)
        {
            if (context.Response.HasStarted)
                return;

            context.Response.Clear();
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/problem+json";

            var problem = new ProblemDetails
            {
                Type = $"urn:icscore:error:{code.ToLowerInvariant()}",
                Title = message,
                Status = statusCode,
                Detail = detail,
                Instance = context.Request.Path
            };
            problem.Extensions["code"] = code;
            problem.Extensions["traceId"] = Activity.Current?.Id ?? context.TraceIdentifier;

            await context.Response.WriteAsJsonAsync(
                problem,
                options: null,
                contentType: "application/problem+json",
                cancellationToken: context.RequestAborted);
        }

        private static int ResolveBusinessStatusCode(string code)
        {
            if (code is "INVALID_TOKEN" or
                "INVALID_CREDENTIALS" or
                "AUTH_REFRESH_TOKEN_INVALID" or
                "AUTH_REFRESH_TOKEN_EXPIRED" or
                "AUTH_REFRESH_TOKEN_REUSE_DETECTED")
            {
                return StatusCodes.Status401Unauthorized;
            }

            if (code.EndsWith("_NOT_FOUND", StringComparison.OrdinalIgnoreCase) ||
                code.EndsWith("NOT_FOUND", StringComparison.OrdinalIgnoreCase))
                return StatusCodes.Status404NotFound;

            if (code.Contains("CONCURRENCY_CONFLICT", StringComparison.OrdinalIgnoreCase))
                return StatusCodes.Status409Conflict;

            if (code.Contains("VERSION_CONFLICT", StringComparison.OrdinalIgnoreCase) ||
                code.Contains("IDEMPOTENCY_CONFLICT", StringComparison.OrdinalIgnoreCase) ||
                code.EndsWith("_ALREADY_EXISTS", StringComparison.OrdinalIgnoreCase))
                return StatusCodes.Status409Conflict;

            if (code.Contains("ACTOR_NOT_ALLOWED", StringComparison.OrdinalIgnoreCase) ||
                code.Contains("UNAUTHORIZED", StringComparison.OrdinalIgnoreCase))
                return StatusCodes.Status403Forbidden;

            return StatusCodes.Status400BadRequest;
        }
    }
}
