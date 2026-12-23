using BillerContracts.Requests.Invoice;
using FluentValidation;

namespace Validators.Invoice;

/// <summary>
/// Invoice status update validation
/// </summary>
public class InvoiceUpdateStatusValidator : AbstractValidator<InvoiceUpdateStatusRequest>
{
    /// <summary>
    /// Validation
    /// </summary>
    public InvoiceUpdateStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage(x => $"Invalid invoice status: {x.Status}");
    }
}
