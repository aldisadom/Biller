using BillerContracts.Requests.Series;
using AwesomeAssertions;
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == propertyName);
    }

    [Theory]
    [InlineData("ABCDEFGHIJ", true, Label = "name of 10 characters is accepted")]
    [InlineData("ABCDEFGHIJK", false, Label = "name of 11 characters is rejected")]
    [InlineData(" ABCDEFGHIJ ", true, Label = "name of 10 characters with surrounding spaces is accepted, it is trimmed")]
    public void Validate_GivenNameLength_ReturnsExpected(string name, bool expected)
    {
        //Arrange
        var request = ValidRequest();
        request.Name = name;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().Be(expected);
    }

    [Theory]
    [InlineData(1, true, Label = "next number 1 is accepted")]
    [InlineData(2026001, true, Label = "next number above 6 digits from old data is accepted")]
    [InlineData(int.MaxValue - 1, true, Label = "largest next number that can still be reserved is accepted")]
    [InlineData(int.MaxValue, false, Label = "next number that would overflow the reservation is rejected")]
    [InlineData(0, false, Label = "next number 0 is rejected")]
    [InlineData(-5, false, Label = "negative next number is rejected")]
    public void Validate_GivenNextNumber_ReturnsExpected(int nextNumber, bool expected)
    {
        //Arrange
        var request = ValidRequest();
        request.NextNumber = nextNumber;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().Be(expected);
    }

    [Fact]
    public void Validate_GivenNullName_IsInvalidWithoutThrowing()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = null!;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(SeriesUpdateRequest.Name));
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
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == propertyName &&
            e.ErrorMessage == $"Please use only characters the invoice PDF can show in {displayName}. Can't show: 🐉 (U+1F409)");
    }

    [Fact]
    public void Validate_GivenLithuanianText_IsValid()
    {
        //Arrange
        var request = ValidRequest();
        request.Name = "ĄŽ-€5";

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }
}
