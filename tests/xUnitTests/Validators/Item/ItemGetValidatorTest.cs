using BillerContracts.Requests.Item;
using AwesomeAssertions;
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
        _validator.Should().BeAssignableTo<PagedRequestValidator<ItemGetRequest>>();
    }

    [Fact]
    public void Validate_GivenSellerIdAndCustomerId_IsValid()
    {
        //Arrange
        var request = new ItemGetRequest { SellerId = Guid.NewGuid(), CustomerId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_GivenEmptyCustomerId_ReturnsCustomerIdMessage()
    {
        //Arrange
        var request = new ItemGetRequest { CustomerId = Guid.Empty };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Should().ContainSingle(e => e.PropertyName == nameof(request.CustomerId))
            .Which.ErrorMessage.Should().Be("Please specify valid customer Id");
    }

    [Fact]
    public void Validate_GivenEmptySellerId_ReturnsSellerIdMessage()
    {
        //Arrange
        var request = new ItemGetRequest { SellerId = Guid.Empty };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Should().ContainSingle(e => e.PropertyName == nameof(request.SellerId))
            .Which.ErrorMessage.Should().Be("Please specify valid seller Id");
    }
}
