using BillerContracts.Requests.User;
using AwesomeAssertions;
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
        _validator.Should().BeAssignableTo<PagedRequestValidator<UserGetRequest>>();
    }
}
