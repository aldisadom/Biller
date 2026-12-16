using BillerContracts.Requests.Invoice;
using AwesomeAssertions;
using Validators.Invoice;

namespace xUnitTests.Validators.Invoice;

public class InvoiceItemValidatorTest
{
    private readonly InvoiceItemValidator _validator = new(RepoFonts.CalibriChecker);

    [Fact]
    public void Validate_GivenValidRequest_IsValid()
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 2 };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_GivenEmptyId_IsInvalid()
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.Empty, Quantity = 1 };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Id));
    }

    [Theory]
    [InlineData(0, Label = "zero quantity is rejected")]
    [InlineData(-1, Label = "negative quantity is rejected")]
    [InlineData(-10, Label = "larger negative quantity is rejected")]
    public void Validate_GivenQuantityNotGreaterThanZero_IsInvalid(decimal quantity)
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = quantity };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Quantity));
    }

    [Theory]
    [InlineData(1, Label = "whole quantity is accepted")]
    [InlineData(0.5, Label = "fractional quantity is accepted")]
    [InlineData(100, Label = "large quantity is accepted")]
    public void Validate_GivenValidQuantity_IsValid(decimal quantity)
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = quantity };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(0, Label = "version zero is rejected")]
    [InlineData(-1, Label = "negative version is rejected")]
    public void Validate_GivenVersionBelowOne_IsInvalid(int version)
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 1, Version = version };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Version)
            && e.ErrorMessage == $"Please specify item version >= 1 for {request.Id}");
    }

    [Theory]
    [InlineData(null, Label = "no version is accepted, it means the latest")]
    [InlineData(1, Label = "version one is accepted")]
    public void Validate_GivenNoVersionOrVersionFromOne_IsValid(int? version)
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 1, Version = version };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_GivenCommentThePdfCannotShow_IsInvalid()
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 2, Comments = "Dragon 🐉" };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.Comments) &&
            e.ErrorMessage == "Please use only characters the invoice PDF can show in Comments. Can't show: 🐉 (U+1F409)");
    }

    [Fact]
    public void Validate_GivenLithuanianComment_IsValid()
    {
        //Arrange
        var request = new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 2, Comments = "Ąžuolų šėtra €5" };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }
}
