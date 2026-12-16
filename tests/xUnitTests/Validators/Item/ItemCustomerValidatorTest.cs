using BillerContracts.Requests.Item;
using AwesomeAssertions;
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, Label = "zero price is rejected")]
    [InlineData(-1, Label = "negative price is rejected")]
    public void Validate_GivenPriceNotGreaterThanZero_ReturnsPriceMessage(double price)
    {
        //Arrange
        var request = new ItemCustomerRequest { Price = (decimal)price };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Should().ContainSingle(e => e.PropertyName == nameof(request.Price))
            .Which.ErrorMessage.Should().Be("Please provide price that must be > 0");
    }
}
