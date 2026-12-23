using BillerContracts.Enums;
using BillerContracts.Requests.Invoice;
using AwesomeAssertions;
using Validators.Invoice;

namespace xUnitTests.Validators.Invoice;

public class InvoiceUpdateStatusValidatorTest
{
    private readonly InvoiceUpdateStatusValidator _validator = new();

    [Theory]
    [InlineData(InvoiceStatus.Payed, Label = "payed is valid")]
    [InlineData(InvoiceStatus.OverDue, Label = "overdue is valid here; the service refuses it")]
    public void Validate_GivenDefinedStatus_IsValid(InvoiceStatus status)
    {
        //Arrange
        var request = new InvoiceUpdateStatusRequest { Id = Guid.NewGuid(), Status = status };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_GivenUndefinedStatus_IsInvalidWithItsNumber()
    {
        //Arrange
        var request = new InvoiceUpdateStatusRequest { Id = Guid.NewGuid(), Status = (InvoiceStatus)99 };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().ContainSingle(e => e.PropertyName == nameof(request.Status))
            .Which.ErrorMessage.Should().Be("Invalid invoice status: 99");
    }
}
