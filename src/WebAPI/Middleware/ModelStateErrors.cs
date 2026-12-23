using FluentValidation;
using Microsoft.AspNetCore.Mvc;

namespace WebAPI.Middleware;

/// <summary>
/// Model binding errors, thrown so <see cref="ErrorChecking"/> answers and logs them like the other validation errors
/// </summary>
public static class ModelStateErrors
{
    /// <summary>
    /// Shown for an error that has only an exception, so its text doesn't reach the client
    /// </summary>
    public const string InvalidInputMessage = "The input was not valid.";

    /// <summary>
    /// Throws a <see cref="ValidationException"/> with every binding error, one per line
    /// </summary>
    /// <param name="context">action whose model state is invalid</param>
    /// <returns>never returns</returns>
    public static IActionResult ThrowValidationException(ActionContext context)
    {
        IEnumerable<string> errors = context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => string.IsNullOrEmpty(e.ErrorMessage) ? InvalidInputMessage : e.ErrorMessage);

        throw new ValidationException(string.Join(Environment.NewLine, errors));
    }
}
