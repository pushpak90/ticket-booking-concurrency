using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using SeatHold.Application.Common.Exceptions;

namespace SeatHold.Api.Middleware;

/// <summary>
/// Translates application and unhandled exceptions into RFC 7807 ProblemDetails responses.
/// </summary>
public sealed class ExceptionHandlingMiddleware(
    RequestDelegate next,
    ILogger<ExceptionHandlingMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

        ProblemDetails problem = exception switch
        {
            AppValidationException validationEx => CreateValidationProblem(validationEx, traceId),
            ConflictException conflictEx => CreateConflictProblem(conflictEx, traceId),
            AppException appEx => CreateAppProblem(appEx, traceId),
            _ => CreateUnexpectedProblem(context, exception, traceId)
        };

        context.Response.StatusCode = problem.Status ?? StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/problem+json";

        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, problem.GetType(), JsonOptions));
    }

    private static ValidationProblemDetails CreateValidationProblem(
        AppValidationException exception,
        string traceId)
    {
        var problem = new ValidationProblemDetails(exception.Errors)
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            Title = exception.Title,
            Status = exception.StatusCode,
            Detail = exception.Message
        };
        problem.Extensions["traceId"] = traceId;
        return problem;
    }

    private static ProblemDetails CreateConflictProblem(
        ConflictException exception,
        string traceId)
    {
        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.5.8",
            Title = exception.Title,
            Status = exception.StatusCode,
            Detail = exception.Message
        };
        problem.Extensions["traceId"] = traceId;
        if (exception.UnavailableSeatIds is not null)
        {
            problem.Extensions["unavailableSeatIds"] = exception.UnavailableSeatIds;
        }

        return problem;
    }

    private static ProblemDetails CreateAppProblem(AppException exception, string traceId)
    {
        var type = exception.StatusCode switch
        {
            400 => "https://tools.ietf.org/html/rfc7231#section-6.5.1",
            401 => "https://tools.ietf.org/html/rfc7235#section-3.1",
            404 => "https://tools.ietf.org/html/rfc7231#section-6.5.4",
            422 => "https://tools.ietf.org/html/rfc4918#section-11.2",
            _ => "https://tools.ietf.org/html/rfc7231#section-6.5.1"
        };

        var problem = new ProblemDetails
        {
            Type = type,
            Title = exception.Title,
            Status = exception.StatusCode,
            Detail = exception.Message
        };
        problem.Extensions["traceId"] = traceId;
        return problem;
    }

    private ProblemDetails CreateUnexpectedProblem(
        HttpContext context,
        Exception exception,
        string traceId)
    {
        logger.LogError(
            exception,
            "Unhandled exception for {Method} {Path} (TraceId: {TraceId})",
            context.Request.Method,
            context.Request.Path,
            traceId);

        var problem = new ProblemDetails
        {
            Type = "https://tools.ietf.org/html/rfc7231#section-6.6.1",
            Title = "An unexpected error occurred.",
            Status = StatusCodes.Status500InternalServerError,
            Detail = "An unexpected error occurred while processing your request."
        };
        problem.Extensions["traceId"] = traceId;
        return problem;
    }
}
