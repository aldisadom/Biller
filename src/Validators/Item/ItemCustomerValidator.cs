using BillerContracts.Requests.Item;
using FluentValidation;

namespace Validators.Item;

/// <summary>
/// Item customer price validation
/// </summary>
public class ItemCustomerValidator : AbstractValidator<ItemCustomerRequest>
{
    /// <summary>
    /// Validation
    /// </summary>
    public ItemCustomerValidator()
    {
        RuleFor(x => x.Price).GreaterThan(0.0M).When(x => x.Price is not null)
            .WithMessage("Please provide price that must be > 0");
    }
}
