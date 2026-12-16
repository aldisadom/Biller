using BillerContracts.Requests.Invoice;
using AwesomeAssertions;
using Validators;
using FluentValidation.Results;
using Validators.Invoice;

namespace xUnitTests.Validators.Invoice;

public class InvoiceGetValidatorTest
{
    private readonly InvoiceGetValidator _validator = new();

    [Fact]
    public void Validate_GivenDefaultRequest_IsValid()
    {
        //Arrange
        var request = new InvoiceGetRequest();

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
        _validator.Should().BeAssignableTo<PagedRequestValidator<InvoiceGetRequest>>();
    }

    [Fact]
    public void Validate_GivenAllFilters_IsValid()
    {
        //Arrange
        var request = new InvoiceGetRequest { UserId = Guid.NewGuid(), SellerId = Guid.NewGuid(), CustomerId = Guid.NewGuid() };

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<InvoiceGetRequest, string, string>> EmptyFilterTestData()
    {
        yield return new(new InvoiceGetRequest { UserId = Guid.Empty }, nameof(InvoiceGetRequest.UserId), "Please specify valid user Id") { Label = "empty user id is rejected" };
        yield return new(new InvoiceGetRequest { SellerId = Guid.Empty }, nameof(InvoiceGetRequest.SellerId), "Please specify valid seller Id") { Label = "empty seller id is rejected" };
        yield return new(new InvoiceGetRequest { CustomerId = Guid.Empty }, nameof(InvoiceGetRequest.CustomerId), "Please specify valid customer Id") { Label = "empty customer id is rejected" };
    }

    [Theory]
    [MemberData(nameof(EmptyFilterTestData))]
    public void Validate_GivenEmptyFilter_ReturnsItsMessage(InvoiceGetRequest request, string propertyName, string expectedMessage)
    {
        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Should().ContainSingle()
            .Which.Should().Match<ValidationFailure>(e => e.PropertyName == propertyName && e.ErrorMessage == expectedMessage);
    }
}
