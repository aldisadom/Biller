using BillerContracts.Requests.Series;
using FluentValidation.TestHelper;
using Validators.Series;

namespace xUnitTests.Validators.Series;

public class SeriesUpdateValidatorTest
{
    private readonly SeriesUpdateValidator _validator = new(RepoFonts.CalibriChecker);

    private static SeriesUpdateRequest ValidRequest() => new()
    {
        Id = Guid.NewGuid(),
        Name = "WF",
        NextNumber = 1
    };

    [Fact]
    public void Validate_GivenValidRequest_IsValid()
    {
        //Arrange
        var request = ValidRequest();

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    public static IEnumerable<TheoryDataRow<Action<SeriesUpdateRequest>, string>> GetEmptyRequiredFieldTestData()
    {
        yield return new(r => r.Id = Guid.Empty, nameof(SeriesUpdateRequest.Id)) { Label = "empty id is rejected" };
        yield return new(r => r.Name = string.Empty, nameof(SeriesUpdateRequest.Name)) { Label = "empty name is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetEmptyRequiredFieldTestData))]
    public void Validate_GivenEmptyRequiredField_IsInvalid(Action<SeriesUpdateRequest> clearField, string propertyName)
    {
        //Arrange
        var request = ValidRequest();
        clearField(request);

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(propertyName).Only();
    }

    [Theory]
    [InlineData("ABCDEFGHIJ", Label = "name of 10 characters is accepted")]
    [InlineData(" ABCDEFGHIJ ", Label = "name of 10 characters with surrounding spaces is accepted, it is trimmed")]
    public void Validate_GivenNameOf10Characters_IsValid(string name)
    {
        //Arrange
        var request = ValidRequest();
        request.Name = name;

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenNameOf11Characters_IsInvalid()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = "ABCDEFGHIJK";

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.Name).Only();
    }

    [Theory]
    [InlineData(1, Label = "next number 1 is accepted")]
    [InlineData(2026001, Label = "next number above 6 digits from old data is accepted")]
    [InlineData(int.MaxValue - 1, Label = "largest next number that can still be reserved is accepted")]
    public void Validate_GivenNextNumberInRange_IsValid(int nextNumber)
    {
        //Arrange
        var request = ValidRequest();
        request.NextNumber = nextNumber;

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(int.MaxValue, Label = "next number that would overflow the reservation is rejected")]
    [InlineData(0, Label = "next number 0 is rejected")]
    [InlineData(-5, Label = "negative next number is rejected")]
    public void Validate_GivenNextNumberOutOfRange_IsInvalid(int nextNumber)
    {
        //Arrange
        var request = ValidRequest();
        request.NextNumber = nextNumber;

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.NextNumber).Only();
    }

    [Fact]
    public void Validate_GivenNullName_IsInvalidWithoutThrowing()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = null!;

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.Name).Only();
    }

    public static IEnumerable<TheoryDataRow<Action<SeriesUpdateRequest>, string, string>> GetPdfTextFieldTestData()
    {
        yield return new(r => r.Name = "Dragon 🐉", nameof(SeriesUpdateRequest.Name), "Name") { Label = "emoji in name is rejected and named" };
    }

    [Theory]
    [MemberData(nameof(GetPdfTextFieldTestData))]
    public void Validate_GivenCharacterThePdfCannotShow_IsInvalid(Action<SeriesUpdateRequest> setField, string propertyName, string displayName)
    {
        //Arrange
        var request = ValidRequest();
        setField(request);

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(propertyName)
            .WithErrorMessage($"Please use only characters the invoice PDF can show in {displayName}. Can't show: 🐉 (U+1F409)")
            .Only();
    }

    [Fact]
    public void Validate_GivenLithuanianText_IsValid()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = "ĄŽ-€5";

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }
}
