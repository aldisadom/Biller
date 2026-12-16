using BillerContracts.Requests.User;
using AwesomeAssertions;
using Validators.User;

namespace xUnitTests.Validators.User;

public class UserAddValidatorTest
{
    private readonly UserAddValidator _validator = new(RepoFonts.CalibriChecker);

    private static UserAddRequest ValidRequest() => new()
    {
        Name = "John",
        LastName = "Doe",
        Email = "john.doe@example.com",
        Password = "password123"
    };

    [Fact]
    public void Validate_GivenValidRequest_IsValid()
    {
        //Arrange
        var request = ValidRequest();

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<Action<UserAddRequest>, string>> GetEmptyRequiredFieldTestData()
    {
        yield return new(r => r.Name = string.Empty, nameof(UserAddRequest.Name)) { Label = "empty name is rejected" };
        yield return new(r => r.LastName = string.Empty, nameof(UserAddRequest.LastName)) { Label = "empty last name is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetEmptyRequiredFieldTestData))]
    public void Validate_GivenEmptyRequiredField_IsInvalid(Action<UserAddRequest> clearField, string propertyName)
    {
        //Arrange
        var request = ValidRequest();
        clearField(request);

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == propertyName);
    }

    [Theory]
    [InlineData("notanemail", Label = "text without an at sign is rejected")]
    [InlineData("@nodomain.com", Label = "address without a local part is rejected")]
    [InlineData("trailing.dot@example.com.", Label = "domain ending with a dot is rejected")]
    [InlineData("", Label = "empty email is rejected")]
    public void Validate_GivenInvalidEmail_IsInvalid(string email)
    {
        //Arrange
        var request = ValidRequest();
        request.Email = email;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Email));
    }

    [Theory]
    [InlineData("", Label = "empty password is rejected")]
    [InlineData("abc", Label = "three letter password is rejected")]
    [InlineData("short", Label = "five letter password is rejected")]
    public void Validate_GivenWeakPassword_IsInvalid(string password)
    {
        //Arrange
        var request = ValidRequest();
        request.Password = password;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Password));
    }

    [Theory]
    [InlineData("password1", Label = "letters with a digit are accepted")]
    [InlineData("longenoughpassword", Label = "long lowercase password is accepted")]
    [InlineData("12345678", Label = "eight digit password is accepted")]
    public void Validate_GivenSufficientPassword_IsValid(string password)
    {
        //Arrange
        var request = ValidRequest();
        request.Password = password;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<Action<UserAddRequest>, string, string>> GetPdfTextFieldTestData()
    {
        yield return new(r => r.Name = "Dragon 🐉", nameof(UserAddRequest.Name), "Name") { Label = "emoji in name is rejected and named" };
        yield return new(r => r.LastName = "Dragon 🐉", nameof(UserAddRequest.LastName), "Last Name") { Label = "emoji in last name is rejected and named" };
        yield return new(r => r.Email = "Dragon 🐉", nameof(UserAddRequest.Email), "Email") { Label = "emoji in email is rejected and named" };
    }

    [Theory]
    [MemberData(nameof(GetPdfTextFieldTestData))]
    public void Validate_GivenCharacterThePdfCannotShow_IsInvalid(Action<UserAddRequest> setField, string propertyName, string displayName)
    {
        //Arrange
        var request = ValidRequest();
        setField(request);

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == propertyName &&
            e.ErrorMessage == $"Please use only characters the invoice PDF can show in {displayName}. Can't show: 🐉 (U+1F409)");
    }

    [Fact]
    public void Validate_GivenWellFormedEmailWithCharacterThePdfCannotShow_HasOnlyThatError()
    {
        //Arrange
        var request = ValidRequest();
        request.Email = "drogon🐉@example.com";

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Should().ContainSingle().Which.ErrorMessage.Should()
            .Be("Please use only characters the invoice PDF can show in Email. Can't show: 🐉 (U+1F409)");
    }

    [Fact]
    public void Validate_GivenLithuanianText_IsValid()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = "Ąžuolų šėtra €5";

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }
}
