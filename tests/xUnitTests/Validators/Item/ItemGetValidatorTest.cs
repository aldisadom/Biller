using BillerContracts.Requests.Item;
using AwesomeAssertions;
using FluentValidation.TestHelper;
using Validators;
using Validators.Item;

namespace xUnitTests.Validators.Item;

public class ItemGetValidatorTest
{
    private readonly ItemGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new ItemGetRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
        _validator.Should().BeAssignableTo<PagedRequestValidator<ItemGetRequest>>();
    }

    [Fact]
    public void Validate_GivenSellerIdAndCustomerId_IsValid()
    {
        //Arrange
        var request = new ItemGetRequest { SellerId = Guid.NewGuid(), CustomerId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenEmptyCustomerId_ReturnsCustomerIdMessage()
    {
        //Arrange
        var request = new ItemGetRequest { CustomerId = Guid.Empty };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.CustomerId)
            .WithErrorMessage("Please specify valid customer Id")
            .Only();
    }

    [Fact]
    public void Validate_GivenEmptySellerId_ReturnsSellerIdMessage()
    {
        //Arrange
        var request = new ItemGetRequest { SellerId = Guid.Empty };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.SellerId)
            .WithErrorMessage("Please specify valid seller Id")
            .Only();
    }
}
