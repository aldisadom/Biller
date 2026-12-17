using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Enums;
using BillerContracts.Requests.Customer;
using BillerContracts.Responses;
using BillerContracts.Responses.Customer;
using AwesomeAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using WebAPI.Controllers;

namespace xUnitTests.WebAPI.Controllers;

public class CustomerControllerTest
{
    private readonly Mock<ICustomerService> _customerServiceMock;
    private readonly Mock<IValidator<CustomerAddRequest>> _validatorAddMock;
    private readonly Mock<IValidator<CustomerUpdateRequest>> _validatorUpdateMock;
    private readonly Mock<IValidator<CustomerGetRequest>> _validatorGetMock;
    private readonly CustomerController _customerController;
    private readonly Guid _customer1Id = Guid.NewGuid();
    private readonly Guid _customer2Id = Guid.NewGuid();
    private readonly Guid _sellerId = Guid.NewGuid();

    public CustomerControllerTest()
    {
        _customerServiceMock = new Mock<ICustomerService>(MockBehavior.Strict);
        _validatorAddMock = new Mock<IValidator<CustomerAddRequest>>(MockBehavior.Strict);
        _validatorUpdateMock = new Mock<IValidator<CustomerUpdateRequest>>(MockBehavior.Strict);
        _validatorGetMock = new Mock<IValidator<CustomerGetRequest>>(MockBehavior.Strict);

        _customerController = new CustomerController(
            _customerServiceMock.Object,
            new Mock<ILogger<CustomerController>>().Object,
            _validatorAddMock.Object,
            _validatorUpdateMock.Object,
            _validatorGetMock.Object);
    }

    [Fact]
    public async Task Get_GivenValidId_ReturnsOkWithCustomerResponse()
    {
        //Arrange
        var customer = new CustomerModel
        {
            Id = _customer1Id,
            SellerId = _sellerId
        };

        _customerServiceMock.Setup(s => s.Get(customer.Id))
            .ReturnsAsync(customer);

        //Act
        var actionResult = await _customerController.Get(customer.Id);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(customer.ToResponse());

        _customerServiceMock.Verify(s => s.Get(customer.Id), Times.Once());
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenQuery_ReturnsOkWithCustomerListResponse()
    {
        //Arrange
        var query = new CustomerGetRequest { SellerId = Guid.NewGuid(), Page = 3, PageSize = PageSize.p50 };
        var customers = new List<CustomerModel>
        {
            new() { Id = _customer1Id, SellerId = _sellerId },
            new() { Id = _customer2Id, SellerId = _sellerId }
        };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult());
        _customerServiceMock.Setup(s => s.Get(query))
            .ReturnsAsync((customers, 102, 2));

        //Act
        var actionResult = await _customerController.Get(query);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(new CustomerListResponse
            {
                Customers = customers.Select(c => c.ToResponse()).ToList(),
                TotalCount = 102,
                Page = 2,
                PageSize = PageSize.p50
            });

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _customerServiceMock.Verify(s => s.Get(query), Times.Once());
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenInvalidQuery_ThrowsValidationException()
    {
        //Arrange
        var query = new CustomerGetRequest { PageSize = (PageSize)7 };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult([new ValidationFailure(nameof(query.PageSize), "invalid value")]));

        //Act
        Func<Task> act = () => _customerController.Get(query);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenValidRequest_ReturnsCreatedWithAddResponse()
    {
        //Arrange
        var request = new CustomerAddRequest
        {
            SellerId = _sellerId
        };

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _customerServiceMock.Setup(s => s.Add(request.ToModel()))
            .ReturnsAsync(_customer1Id);

        //Act
        var actionResult = await _customerController.Add(request);

        //Assert
        actionResult.Should().BeOfType<CreatedAtActionResult>()
            .Which.Value.Should().BeEquivalentTo(new AddResponse { Id = _customer1Id });

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _customerServiceMock.Verify(s => s.Add(request.ToModel()), Times.Once());
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenValidRequest_ReturnsNoContent()
    {
        //Arrange
        var request = new CustomerUpdateRequest
        {
            Id = Guid.NewGuid()
        };

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _customerServiceMock.Setup(s => s.Update(request.ToModel()))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _customerController.Update(request);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _customerServiceMock.Verify(s => s.Update(request.ToModel()), Times.Once());
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_GivenValidId_ReturnsNoContent()
    {
        //Arrange
        var id = Guid.NewGuid();

        _customerServiceMock.Setup(s => s.Delete(id))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _customerController.Delete(id);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _customerServiceMock.Verify(s => s.Delete(id), Times.Once());
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new CustomerAddRequest();

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.CompanyName), "invalid value")]));

        //Act
        Func<Task> act = () => _customerController.Add(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _customerServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new CustomerUpdateRequest();

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Id), "invalid value")]));

        //Act
        Func<Task> act = () => _customerController.Update(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _customerServiceMock.VerifyNoOtherCalls();
    }
}
