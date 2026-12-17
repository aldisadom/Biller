using BillerContracts.Requests.Item;
using AwesomeAssertions;
using Validators.Item;

namespace xUnitTests.Validators.Item;

public class ItemAddValidatorTest
{
    private readonly ItemAddValidator _validator = new(RepoFonts.CalibriChecker);

    private static ItemAddRequest ValidRequest() => new()
    {
        SellerId = Guid.NewGuid(),
        Name = "Test Item",
        Price = 9.99m,
        Quantity = 10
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

    public static IEnumerable<TheoryDataRow<Action<ItemAddRequest>, string>> GetEmptyRequiredFieldTestData()
    {
        yield return new(r => r.SellerId = Guid.Empty, nameof(ItemAddRequest.SellerId)) { Label = "empty seller id is rejected" };
        yield return new(r => r.Name = string.Empty, nameof(ItemAddRequest.Name)) { Label = "empty name is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetEmptyRequiredFieldTestData))]
    public void Validate_GivenEmptyRequiredField_IsInvalid(Action<ItemAddRequest> clearField, string propertyName)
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
    [InlineData(0, Label = "zero price is rejected")]
    [InlineData(-0.01, Label = "price just below zero is rejected")]
    [InlineData(-100, Label = "large negative price is rejected")]
    public void Validate_GivenPriceNotGreaterThanZero_IsInvalid(double price)
    {
        //Arrange
        var request = ValidRequest();
        request.Price = (decimal)price;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Price));
    }

    [Theory]
    [InlineData(0, Label = "zero quantity is rejected")]
    [InlineData(-1, Label = "minus one quantity is rejected")]
    [InlineData(-2, Label = "negative quantity below minus one is rejected")]
    [InlineData(-100, Label = "large negative quantity is rejected")]
    public void Validate_GivenNonPositiveQuantity_IsInvalid(decimal quantity)
    {
        //Arrange
        var request = ValidRequest();
        request.Quantity = quantity;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Quantity));
    }

    [Theory]
    [InlineData(1, Label = "whole quantity is accepted")]
    [InlineData(10, Label = "two digit quantity is accepted")]
    [InlineData(100, Label = "large quantity is accepted")]
    public void Validate_GivenValidQuantity_IsValid(decimal quantity)
    {
        //Arrange
        var request = ValidRequest();
        request.Quantity = quantity;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<Action<ItemAddRequest>, string, string>> GetPdfTextFieldTestData()
    {
        yield return new(r => r.Name = "Dragon 🐉", nameof(ItemAddRequest.Name), "Name") { Label = "emoji in name is rejected and named" };
    }

    [Theory]
    [MemberData(nameof(GetPdfTextFieldTestData))]
    public void Validate_GivenCharacterThePdfCannotShow_IsInvalid(Action<ItemAddRequest> setField, string propertyName, string displayName)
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
        request.Name = "Ąžuolų šėtra €5";

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }
}
