using BillerContracts.Enums;
using BillerContracts.Requests.Invoice;
using FluentValidation.TestHelper;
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
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_GivenUndefinedStatus_IsInvalidWithItsNumber()
    {
        //Arrange
        var request = new InvoiceUpdateStatusRequest { Id = Guid.NewGuid(), Status = (InvoiceStatus)99 };

        //Act
        var validationResult = _validator.TestValidate(request);

        //Assert
        validationResult.ShouldHaveValidationErrorFor(r => r.Status)
            .WithErrorMessage("Invalid invoice status: 99")
            .Only();
    }
}
