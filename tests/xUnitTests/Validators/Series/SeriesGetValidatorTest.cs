using BillerContracts.Requests.Series;
using AwesomeAssertions;
using FluentValidation.TestHelper;
using Validators;
using Validators.Series;

namespace xUnitTests.Validators.Series;

public class SeriesGetValidatorTest
{
    private readonly SeriesGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new SeriesGetRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
        _validator.Should().BeAssignableTo<PagedRequestValidator<SeriesGetRequest>>();
    }

    [Fact]
    public void Validate_GivenSellerId_IsValid()
    {
        //Arrange
        var request = new SeriesGetRequest { SellerId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenEmptySellerId_ReturnsSellerIdMessage()
    {
        //Arrange
        var request = new SeriesGetRequest { SellerId = Guid.Empty };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.SellerId)
            .WithErrorMessage("Please specify valid seller Id")
            .Only();
    }
}
