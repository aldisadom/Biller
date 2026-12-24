using BillerContracts.Requests.Item;
using FluentValidation.TestHelper;
using Validators.Item;

namespace xUnitTests.Validators.Item;

public class ItemCustomerValidatorTest
{
    private readonly ItemCustomerValidator _validator = new();

    [Theory]
    [InlineData(null, Label = "no price (the default price) is accepted")]
    [InlineData(0.01, Label = "smallest positive price is accepted")]
    [InlineData(45.0, Label = "own price is accepted")]
    public void Validate_GivenEmptyOrPositivePrice_IsValid(double? price)
    {
        //Arrange
        var request = new ItemCustomerRequest { Price = (decimal?)price };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0, Label = "zero price is rejected")]
    [InlineData(-1, Label = "negative price is rejected")]
    public void Validate_GivenPriceNotGreaterThanZero_ReturnsPriceMessage(double price)
    {
        //Arrange
        var request = new ItemCustomerRequest { Price = (decimal)price };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.Price)
            .WithErrorMessage("Please provide price that must be > 0")
            .Only();
    }
}
