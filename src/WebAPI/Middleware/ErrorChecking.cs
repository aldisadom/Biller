using BillerContracts;
using BillerContracts.Responses;
using Domain.Exceptions;
using FluentValidation;
using Npgsql;
using System.Data.Common;
using System.Net;
using System.Security;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace WebAPI.Middleware;

/// <summary>
/// Error handling middleware
/// </summary>
public class ErrorChecking
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ErrorChecking> _logger;

    // The log keeps Lithuanian letters and quotes as they are, instead of \u escapes
    private static readonly JsonSerializerOptions LogJsonOptions = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// 
    /// </summary>
    /// <param name="next"></param>
    /// <param name="logger"></param>
    public ErrorChecking(RequestDelegate next, ILogger<ErrorChecking> logger)
    {
        _next = next;
        _logger = logger;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="context"></param>
    /// <returns></returns>
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception e)
        {
            ErrorModel errorMessage = e switch
            {
                ValidationException => new("Validation failure", e.Message, HttpStatusCode.BadRequest),
                UnauthorizedAccessException => new("Unauthorized", e.Message, HttpStatusCode.Unauthorized),
                NotImplementedException => new("Not implemented", e.Message, HttpStatusCode.NotImplemented),
                SecurityException => new("Authentication error", e.Message, HttpStatusCode.Unauthorized),
                ArgumentException => new("Argument is incorrect", e.Message, HttpStatusCode.BadRequest),
                NotFoundException => new("Entity not found", e.Message, HttpStatusCode.NotFound),
                PostgresException postgresException => PostgresError(postgresException),
                DbException => new("Database error", e.Message, HttpStatusCode.InternalServerError),
                _ => new("General error", e.Message, HttpStatusCode.InternalServerError)
            };

            await UpdateContextAndLog(errorMessage, context, e);
        }
    }

    private static ErrorModel PostgresError(PostgresException e)
    {
        string constraint = e.ConstraintName ?? "";

        if (e.SqlState == PostgresErrorCodes.UniqueViolation)
            return new("Validation failure", "Key is already used: " + constraint.Split("_")[1], HttpStatusCode.BadRequest);

        if (e.SqlState != PostgresErrorCodes.ForeignKeyViolation)
            return new("Database error", e.Message, HttpStatusCode.InternalServerError);

        // Only the message says which side broke the foreign key: a new or changed referencing row,
        // or a deleted or changed referenced row.
        if (e.MessageText.StartsWith("insert or update", StringComparison.Ordinal))
            return new("Validation failure", "Key does not exist: " + constraint.Split("fk_")[1], HttpStatusCode.BadRequest);

        return new("Validation failure", "Can not delete (please clear all dependants) or update (item not found): " + constraint.Split("fk_")[1], HttpStatusCode.BadRequest);
    }

    private async Task UpdateContextAndLog(ErrorModel errorMessage, HttpContext context, Exception e)
    {
        context.Response.StatusCode = (int)errorMessage.StatusCode;

        //client errors (4xx) are warnings, server errors get the stack trace
        if (context.Response.StatusCode >= 500)
            _logger.LogError(e, "{Message}", JsonSerializer.Serialize(errorMessage, LogJsonOptions));
        else
            _logger.LogWarning("{Message}", JsonSerializer.Serialize(errorMessage, LogJsonOptions));

        ErrorResponse response = new()
        {
            Message = errorMessage.Message,
            ExtendedMessage = errorMessage.ExtendedMessage
        };

        await context.Response.WriteAsJsonAsync(response);
    }
}
