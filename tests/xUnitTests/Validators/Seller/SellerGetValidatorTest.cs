using BillerContracts.Requests.Seller;
using AwesomeAssertions;
using FluentValidation.TestHelper;
using Validators;
using Validators.Seller;

namespace xUnitTests.Validators.Seller;

public class SellerGetValidatorTest
{
    private readonly SellerGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new SellerGetRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
        _validator.Should().BeAssignableTo<PagedRequestValidator<SellerGetRequest>>();
    }

    [Fact]
    public void Validate_GivenUserId_IsValid()
    {
        //Arrange
        var request = new SellerGetRequest { UserId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenEmptyUserId_ReturnsUserIdMessage()
    {
        //Arrange
        var request = new SellerGetRequest { UserId = Guid.Empty };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.UserId)
            .WithErrorMessage("Please specify valid user Id")
            .Only();
    }
}
