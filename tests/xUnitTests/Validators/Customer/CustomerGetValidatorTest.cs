using BillerContracts.Requests.Customer;
using AwesomeAssertions;
using FluentValidation.TestHelper;
using Validators;
using Validators.Customer;

namespace xUnitTests.Validators.Customer;

public class CustomerGetValidatorTest
{
    private readonly CustomerGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new CustomerGetRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
        _validator.Should().BeAssignableTo<PagedRequestValidator<CustomerGetRequest>>();
    }

    [Fact]
    public void Validate_GivenSellerId_IsValid()
    {
        //Arrange
        var request = new CustomerGetRequest { SellerId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenEmptySellerId_ReturnsSellerIdMessage()
    {
        //Arrange
        var request = new CustomerGetRequest { SellerId = Guid.Empty };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.SellerId)
            .WithErrorMessage("Please specify valid seller Id")
            .Only();
    }
}
