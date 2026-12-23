using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Enums;
using BillerContracts.Requests.Invoice;
using BillerContracts.Responses;
using BillerContracts.Responses.Invoice;
using AwesomeAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Moq;
using WebAPI.Controllers;

namespace xUnitTests.WebAPI.Controllers;

public class InvoiceControllerTest
{
    private readonly Mock<IInvoiceService> _invoiceServiceMock;
    private readonly Mock<IValidator<InvoiceAddRequest>> _validatorAddMock;
    private readonly Mock<IValidator<InvoiceGenerateRequest>> _validatorGenerateMock;
    private readonly Mock<IValidator<InvoiceUpdateRequest>> _validatorUpdateMock;
    private readonly Mock<IValidator<InvoiceGetRequest>> _validatorGetMock;
    private readonly Mock<IValidator<InvoiceUpdateStatusRequest>> _validatorUpdateStatusMock;
    private readonly InvoiceController _invoiceController;
    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _customerId = Guid.NewGuid();

    public InvoiceControllerTest()
    {
        _invoiceServiceMock = new Mock<IInvoiceService>(MockBehavior.Strict);
        _validatorAddMock = new Mock<IValidator<InvoiceAddRequest>>(MockBehavior.Strict);
        _validatorGenerateMock = new Mock<IValidator<InvoiceGenerateRequest>>(MockBehavior.Strict);
        _validatorUpdateMock = new Mock<IValidator<InvoiceUpdateRequest>>(MockBehavior.Strict);
        _validatorGetMock = new Mock<IValidator<InvoiceGetRequest>>(MockBehavior.Strict);
        _validatorUpdateStatusMock = new Mock<IValidator<InvoiceUpdateStatusRequest>>(MockBehavior.Strict);

        _invoiceController = new InvoiceController(
            _invoiceServiceMock.Object,
            _validatorAddMock.Object,
            _validatorGenerateMock.Object,
            _validatorUpdateMock.Object,
            _validatorGetMock.Object,
            _validatorUpdateStatusMock.Object);
    }

    private InvoiceModelFull CreateInvoice() => new()
    {
        Id = Guid.NewGuid(),
        UserId = _userId,
        SellerId = _sellerId,
        CustomerId = _customerId,
        User = new UserModel { Id = _userId },
        Seller = new SellerModel { Id = _sellerId },
        Customer = new CustomerModel { Id = _customerId },
        Items = [new InvoiceItemModel { ItemId = Guid.NewGuid() }]
    };

    [Fact]
    public async Task Get_GivenValidId_ReturnsOkWithInvoiceResponse()
    {
        //Arrange
        var invoice = CreateInvoice();

        _invoiceServiceMock.Setup(s => s.Get(invoice.Id))
            .ReturnsAsync(invoice);

        //Act
        var actionResult = await _invoiceController.Get(invoice.Id);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(invoice.ToResponse());

        _invoiceServiceMock.Verify(s => s.Get(invoice.Id), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenQuery_ReturnsOkWithInvoiceListResponse()
    {
        //Arrange
        var query = new InvoiceGetRequest { UserId = Guid.NewGuid(), Page = 3, PageSize = PageSize.p50 };
        var invoices = new List<InvoiceModelFull> { CreateInvoice(), CreateInvoice() };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult());
        _invoiceServiceMock.Setup(s => s.Get(query))
            .ReturnsAsync((invoices, 102, 2));

        //Act
        var actionResult = await _invoiceController.Get(query);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(new InvoiceListResponse
            {
                Invoices = invoices.Select(i => i.ToResponse()).ToList(),
                TotalCount = 102,
                Page = 2,
                PageSize = PageSize.p50
            });

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _invoiceServiceMock.Verify(s => s.Get(query), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenInvalidQuery_ThrowsValidationException()
    {
        //Arrange
        var query = new InvoiceGetRequest { PageSize = (PageSize)7 };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult([new ValidationFailure(nameof(query.PageSize), "invalid value")]));

        //Act
        Func<Task> act = () => _invoiceController.Get(query);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenValidRequest_ReturnsCreatedWithAddResponse()
    {
        //Arrange
        var newId = Guid.NewGuid();
        var request = new InvoiceAddRequest
        {
            UserId = Guid.NewGuid(),
            SellerId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid()
        };

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _invoiceServiceMock.Setup(s => s.Add(It.Is<InvoiceModel>(m =>
                m.UserId == request.UserId &&
                m.SellerId == request.SellerId &&
                m.CustomerId == request.CustomerId)))
            .ReturnsAsync(newId);

        //Act
        var actionResult = await _invoiceController.Add(request);

        //Assert
        actionResult.Should().BeOfType<CreatedAtActionResult>()
            .Which.Value.Should().BeEquivalentTo(new AddResponse { Id = newId });

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _invoiceServiceMock.Verify(s => s.Add(It.Is<InvoiceModel>(m =>
                m.UserId == request.UserId &&
                m.SellerId == request.SellerId &&
                m.CustomerId == request.CustomerId)), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenValidRequest_ReturnsNoContent()
    {
        //Arrange
        var request = new InvoiceUpdateRequest
        {
            Id = Guid.NewGuid(),
            SellerId = Guid.NewGuid(),
            CustomerId = Guid.NewGuid()
        };

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _invoiceServiceMock.Setup(s => s.Update(It.Is<InvoiceModel>(m =>
                m.Id == request.Id &&
                m.SellerId == request.SellerId &&
                m.CustomerId == request.CustomerId)))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _invoiceController.Update(request);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _invoiceServiceMock.Verify(s => s.Update(It.Is<InvoiceModel>(m =>
                m.Id == request.Id &&
                m.SellerId == request.SellerId &&
                m.CustomerId == request.CustomerId)), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateStatus_GivenRequest_ReturnsNoContent()
    {
        //Arrange
        var request = new InvoiceUpdateStatusRequest
        {
            Id = Guid.NewGuid(),
            Status = InvoiceStatus.Payed
        };

        _validatorUpdateStatusMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _invoiceServiceMock.Setup(s => s.UpdateStatus(request))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _invoiceController.UpdateStatus(request);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _validatorUpdateStatusMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateStatusMock.VerifyNoOtherCalls();
        _invoiceServiceMock.Verify(s => s.UpdateStatus(request), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_GivenValidId_ReturnsNoContent()
    {
        //Arrange
        var id = Guid.NewGuid();

        _invoiceServiceMock.Setup(s => s.Delete(id))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _invoiceController.Delete(id);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _invoiceServiceMock.Verify(s => s.Delete(id), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GeneratePDF_GivenValidRequest_ReturnsFileStreamResult()
    {
        //Arrange
        var memoryStream = new MemoryStream("pdf-content"u8.ToArray());
        var fileName = "invoice.pdf";
        var request = new InvoiceGenerateRequest
        {
            Id = Guid.NewGuid(),
            LanguageCode = Language.LT,
            DocumentType = DocumentType.Invoice
        };

        _validatorGenerateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _invoiceServiceMock.Setup(s => s.GeneratePDF(request.Id, request.LanguageCode, request.DocumentType))
            .ReturnsAsync((memoryStream, fileName));

        //Act
        var actionResult = await _invoiceController.GeneratePDF(request);

        //Assert
        actionResult.Should().BeOfType<FileStreamResult>()
            .Which.ContentType.Should().Be("application/pdf");

        _validatorGenerateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorGenerateMock.VerifyNoOtherCalls();
        _invoiceServiceMock.Verify(s => s.GeneratePDF(request.Id, request.LanguageCode, request.DocumentType), Times.Once());
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new InvoiceAddRequest();

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.CustomerId), "invalid value")]));

        //Act
        Func<Task> act = () => _invoiceController.Add(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new InvoiceUpdateRequest();

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Id), "invalid value")]));

        //Act
        Func<Task> act = () => _invoiceController.Update(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UpdateStatus_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new InvoiceUpdateStatusRequest();

        _validatorUpdateStatusMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Status), "invalid value")]));

        //Act
        Func<Task> act = () => _invoiceController.UpdateStatus(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorUpdateStatusMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateStatusMock.VerifyNoOtherCalls();
        _invoiceServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GeneratePDF_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new InvoiceGenerateRequest();

        _validatorGenerateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Id), "invalid value")]));

        //Act
        Func<Task> act = () => _invoiceController.GeneratePDF(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorGenerateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorGenerateMock.VerifyNoOtherCalls();
        _invoiceServiceMock.VerifyNoOtherCalls();
    }
}
