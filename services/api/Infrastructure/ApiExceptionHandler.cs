using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TheRipplers.Api.Domain;

namespace TheRipplers.Api.Infrastructure;

public sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger, IProblemDetailsService problems) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        var postgres = exception as PostgresException ?? exception.InnerException as PostgresException;
        var status = exception switch
        {
            DomainException domain => domain.Status,
            BadHttpRequestException request when request.StatusCode == 413 => 413,
            InputException or AntiforgeryValidationException or BadHttpRequestException => 400,
            DbUpdateConcurrencyException => 409,
            _ when postgres?.SqlState == PostgresErrorCodes.UniqueViolation => 409,
            _ when postgres?.SqlState == PostgresErrorCodes.ForeignKeyViolation => 409,
            _ when postgres?.SqlState == PostgresErrorCodes.CheckViolation => 400,
            NpgsqlException or DbUpdateException { InnerException: NpgsqlException } => 503,
            Amazon.S3.AmazonS3Exception => 503,
            _ => 500
        };
        var title = exception switch
        {
            DomainException domain => domain.Message,
            InputException => "Validation failed.",
            AntiforgeryValidationException => "A valid CSRF token is required.",
            BadHttpRequestException => "The request is invalid.",
            _ when status == 409 => "The request conflicts with existing data or a concurrent update.",
            _ when status == 400 => "The request violates a data constraint.",
            Amazon.S3.AmazonS3Exception => "Object storage is unavailable. Try again later.",
            _ when status == 503 => "The database service is unavailable.",
            _ => "An unexpected error occurred."
        };
        if (status == 500) logger.LogError("Unhandled API error {ExceptionType}. TraceId: {TraceId}", exception.GetType().Name, context.TraceIdentifier);
        context.Response.StatusCode = status;
        if (status == 503) context.Response.Headers.RetryAfter = "2";
        ProblemDetails detail = exception is InputException input
            ? new HttpValidationProblemDetails(input.Errors) : new ProblemDetails();
        detail.Status = status;
        detail.Title = title;
        detail.Extensions["traceId"] = context.TraceIdentifier;
        return await problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = detail
        });
    }
}
