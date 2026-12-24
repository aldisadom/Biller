using BillerContracts.Requests.User;
using AwesomeAssertions;
using FluentValidation.TestHelper;
using Validators;
using Validators.User;

namespace xUnitTests.Validators.User;

public class UserGetValidatorTest
{
    private readonly UserGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new UserGetRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
        _validator.Should().BeAssignableTo<PagedRequestValidator<UserGetRequest>>();
    }
}
