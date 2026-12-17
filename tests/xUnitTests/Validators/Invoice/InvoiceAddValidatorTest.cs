using BillerContracts.Requests.Invoice;
using AwesomeAssertions;
using Validators.Invoice;

namespace xUnitTests.Validators.Invoice;

public class InvoiceAddValidatorTest
{
    private readonly InvoiceAddValidator _validator = new(RepoFonts.CalibriChecker);

    private static InvoiceAddRequest ValidRequest() => new()
    {
        UserId = Guid.NewGuid(),
        SellerId = Guid.NewGuid(),
        CustomerId = Guid.NewGuid(),
        Items =
        [
            new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 2 }
        ],
        CreatedDate = new DateOnly(2024, 1, 1),
        DueDate = new DateOnly(2024, 1, 31)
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

    public static IEnumerable<TheoryDataRow<Action<InvoiceAddRequest>, string>> GetEmptyRequiredFieldTestData()
    {
        yield return new(r => r.UserId = Guid.Empty, nameof(InvoiceAddRequest.UserId)) { Label = "empty user id is rejected" };
        yield return new(r => r.SellerId = Guid.Empty, nameof(InvoiceAddRequest.SellerId)) { Label = "empty seller id is rejected" };
        yield return new(r => r.CustomerId = Guid.Empty, nameof(InvoiceAddRequest.CustomerId)) { Label = "empty customer id is rejected" };
        yield return new(r => r.Items = [], nameof(InvoiceAddRequest.Items)) { Label = "empty item list is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetEmptyRequiredFieldTestData))]
    public void Validate_GivenEmptyRequiredField_IsInvalid(Action<InvoiceAddRequest> clearField, string propertyName)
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

    [Fact]
    public void Validate_GivenDueDateBeforeCreatedDate_IsInvalid()
    {
        //Arrange
        var request = ValidRequest();
        request.CreatedDate = new DateOnly(2024, 1, 31);
        request.DueDate = new DateOnly(2024, 1, 1);

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == nameof(request.DueDate));
    }

    [Fact]
    public void Validate_GivenDueDateEqualToCreatedDate_IsValid()
    {
        //Arrange
        var request = ValidRequest();
        request.CreatedDate = new DateOnly(2024, 1, 1);
        request.DueDate = new DateOnly(2024, 1, 1);

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    public static IEnumerable<TheoryDataRow<InvoiceItemRequest, string, string>> GetInvalidItemTestData()
    {
        Guid itemId = Guid.NewGuid();

        yield return new(new InvoiceItemRequest { Id = Guid.Empty, Quantity = 1 }, "Items[0].Id", "Please specify item Id") { Label = "item with empty id is rejected" };
        yield return new(new InvoiceItemRequest { Id = itemId, Quantity = 0 }, "Items[0].Quantity", $"Please provide quantity that should > 0 for {itemId}") { Label = "item with zero quantity is rejected" };
        yield return new(new InvoiceItemRequest { Id = itemId, Quantity = -1 }, "Items[0].Quantity", $"Please provide quantity that should > 0 for {itemId}") { Label = "item with negative quantity is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetInvalidItemTestData))]
    public void Validate_GivenInvalidItem_IsInvalid(InvoiceItemRequest invoiceItem, string propertyName, string message)
    {
        //Arrange
        var request = ValidRequest();
        request.Items = [invoiceItem];

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == propertyName && e.ErrorMessage == message);
    }

    [Fact]
    public void Validate_GivenRequestAndItemErrors_ReportsBoth()
    {
        //Arrange
        var request = ValidRequest();
        request.SellerId = Guid.Empty;
        request.Items[0].Quantity = 0;

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.Errors.Select(e => e.PropertyName).Should().BeEquivalentTo([nameof(request.SellerId), "Items[0].Quantity"]);
    }

    public static IEnumerable<TheoryDataRow<Action<InvoiceAddRequest>, string, string>> GetPdfTextFieldTestData()
    {
        yield return new(r => r.Comments = "Dragon 🐉", nameof(InvoiceAddRequest.Comments), "Comments") { Label = "emoji in invoice comment is rejected and named" };
    }

    [Theory]
    [MemberData(nameof(GetPdfTextFieldTestData))]
    public void Validate_GivenCharacterThePdfCannotShow_IsInvalid(Action<InvoiceAddRequest> setField, string propertyName, string displayName)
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
        request.Comments = "Ąžuolų šėtra €5";

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Validate_GivenItemCommentThePdfCannotShow_IsInvalidNamingTheCharacter()
    {
        //Arrange
        var request = ValidRequest();
        request.Items = [new InvoiceItemRequest { Id = Guid.NewGuid(), Quantity = 2, Comments = "Dragon 🐉" }];

        //Act
        var validationResult = _validator.Validate(request);

        //Assert
        validationResult.IsValid.Should().BeFalse();
        validationResult.Errors.Should().Contain(e => e.PropertyName == "Items[0].Comments" &&
            e.ErrorMessage == "Please use only characters the invoice PDF can show in Comments. Can't show: 🐉 (U+1F409)");
    }
}
