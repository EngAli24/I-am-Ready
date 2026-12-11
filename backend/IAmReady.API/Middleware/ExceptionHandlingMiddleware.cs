using System.Diagnostics;
using FluentValidation;
using IAmReady.Domain.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IAmReady.API.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(
        RequestDelegate next,
        ILogger<ExceptionHandlingMiddleware> logger,
        IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers["X-Correlation-Id"].FirstOrDefault()
                            ?? Activity.Current?.Id
                            ?? context.TraceIdentifier;
        context.Response.Headers["X-Correlation-Id"] = correlationId;

        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex, correlationId);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex, string correlationId)
    {
        var (status, title, detail, errors) = ex switch
        {
            ValidationException fv => (
                StatusCodes.Status400BadRequest,
                "Validation Failed",
                "One or more validation errors occurred.",
                fv.Errors
                    .GroupBy(e => e.PropertyName)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray())
            ),
            DomainValidationException dv => (
                StatusCodes.Status400BadRequest,
                "Validation Failed",
                dv.Message,
                dv.Errors?.ToDictionary(k => k.Key, k => k.Value)
            ),
            UnauthorizedAccessException ua => (
                StatusCodes.Status401Unauthorized,
                "Unauthorized",
                ua.Message,
                (Dictionary<string, string[]>?)null
            ),
            ForbiddenException fb => (
                StatusCodes.Status403Forbidden,
                "Forbidden",
                fb.Message,
                (Dictionary<string, string[]>?)null
            ),
            NotFoundException nf => (
                StatusCodes.Status404NotFound,
                "Not Found",
                nf.Message,
                (Dictionary<string, string[]>?)null
            ),
            ConflictException cf => (
                StatusCodes.Status409Conflict,
                "Conflict",
                cf.Message,
                (Dictionary<string, string[]>?)null
            ),
            DbUpdateConcurrencyException => (
                StatusCodes.Status409Conflict,
                "Concurrency Conflict",
                "The resource was modified concurrently. Please retry.",
                (Dictionary<string, string[]>?)null
            ),
            QuotaExceededException qe => (
                StatusCodes.Status429TooManyRequests,
                "Quota Exceeded",
                qe.Message,
                (Dictionary<string, string[]>?)null
            ),
            _ => (
                StatusCodes.Status500InternalServerError,
                "Server Error",
                _env.IsDevelopment() || _env.IsEnvironment("Testing")
                    ? ex.Message
                    : "An unexpected error occurred.",
                (Dictionary<string, string[]>?)null
            )
        };

        if (status >= 500)
        {
            _logger.LogError(ex, "Unhandled exception (CorrelationId={CorrelationId})", correlationId);
        }
        else
        {
            _logger.LogWarning("Handled domain/request error {Status} ({Title}): {Detail} [CorrelationId={CorrelationId}]",
                status, title, detail, correlationId);
        }

        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json";

        if (errors is not null)
        {
            var validationProblem = new ValidationProblemDetails(errors)
            {
                Status = status,
                Title = title,
                Detail = detail,
                Type = $"https://httpstatuses.io/{status}"
            };
            validationProblem.Extensions["traceId"] = correlationId;
            await context.Response.WriteAsJsonAsync(validationProblem);
            return;
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Type = $"https://httpstatuses.io/{status}"
        };
        problem.Extensions["traceId"] = correlationId;
        await context.Response.WriteAsJsonAsync(problem);
    }
}
