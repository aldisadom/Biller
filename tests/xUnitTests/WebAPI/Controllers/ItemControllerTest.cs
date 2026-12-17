using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Enums;
using BillerContracts.Requests.Item;
using BillerContracts.Responses;
using BillerContracts.Responses.Item;
using AwesomeAssertions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Moq;
using WebAPI.Controllers;

namespace xUnitTests.WebAPI.Controllers;

public class ItemControllerTest
{
    private readonly Mock<IItemService> _itemServiceMock;
    private readonly Mock<IValidator<ItemAddRequest>> _validatorAddMock;
    private readonly Mock<IValidator<ItemUpdateRequest>> _validatorUpdateMock;
    private readonly Mock<IValidator<ItemGetRequest>> _validatorGetMock;
    private readonly Mock<IValidator<ItemCustomerRequest>> _validatorCustomerMock;
    private readonly ItemController _itemController;
    private readonly Guid _item1Id = Guid.NewGuid();
    private readonly Guid _item2Id = Guid.NewGuid();
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _customerId = Guid.NewGuid();

    public ItemControllerTest()
    {
        _itemServiceMock = new Mock<IItemService>(MockBehavior.Strict);
        _validatorAddMock = new Mock<IValidator<ItemAddRequest>>(MockBehavior.Strict);
        _validatorUpdateMock = new Mock<IValidator<ItemUpdateRequest>>(MockBehavior.Strict);
        _validatorGetMock = new Mock<IValidator<ItemGetRequest>>(MockBehavior.Strict);
        _validatorCustomerMock = new Mock<IValidator<ItemCustomerRequest>>(MockBehavior.Strict);

        _itemController = new ItemController(
            _itemServiceMock.Object,
            new Mock<ILogger<ItemController>>().Object,
            _validatorAddMock.Object,
            _validatorUpdateMock.Object,
            _validatorGetMock.Object,
            _validatorCustomerMock.Object);
    }

    [Fact]
    public async Task Get_GivenValidId_ReturnsOkWithItemResponse()
    {
        //Arrange
        var item = new ItemModel
        {
            Id = _item1Id,
            SellerId = _sellerId,
            CustomersOnly = true,
            Customers = [new() { CustomerId = _customerId, Price = 45m }]
        };

        _itemServiceMock.Setup(s => s.Get(item.Id, null))
            .ReturnsAsync(item);

        //Act
        var actionResult = await _itemController.Get(item.Id);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(item.ToResponse());

        _itemServiceMock.Verify(s => s.Get(item.Id, null), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenIdAndVersion_ReturnsOkWithThatVersion()
    {
        //Arrange
        var item = new ItemModel
        {
            Id = _item1Id,
            SellerId = _sellerId,
            Version = 2,
            Name = "Wooden throne",
            Price = 8m
        };

        _itemServiceMock.Setup(s => s.Get(item.Id, 2))
            .ReturnsAsync(item);

        //Act
        var actionResult = await _itemController.Get(item.Id, 2);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(item.ToResponse());

        _itemServiceMock.Verify(s => s.Get(item.Id, 2), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    public static IEnumerable<TheoryDataRow<Guid?>> GetVersionsCustomerTestData()
    {
        yield return new(null) { Label = "no customer lists every version" };
        yield return new(Guid.NewGuid()) { Label = "a customer lists every version at its prices" };
    }

    [Theory]
    [MemberData(nameof(GetVersionsCustomerTestData))]
    public async Task GetVersions_GivenId_ReturnsOkWithItemIdAndVersions(Guid? customerId)
    {
        //Arrange
        List<ItemVersionModel> versions =
        [
            new() { Version = 1, Name = "Wooden throne", Price = 8m },
            new() { Version = 2, Name = "Iron throne", Price = 12m }
        ];

        _itemServiceMock.Setup(s => s.GetVersions(_item1Id, customerId))
            .ReturnsAsync(versions);

        ItemVersionListResponse expected = new()
        {
            ItemId = _item1Id,
            Versions = versions.Select(v => v.ToResponse()).ToList()
        };

        //Act
        var actionResult = await _itemController.GetVersions(_item1Id, customerId);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(expected);

        _itemServiceMock.Verify(s => s.GetVersions(_item1Id, customerId), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenQuery_ReturnsOkWithItemListResponse()
    {
        //Arrange
        var query = new ItemGetRequest { CustomerId = Guid.NewGuid(), Page = 3, PageSize = PageSize.p50 };
        var items = new List<ItemModel>
        {
            new() { Id = _item1Id, SellerId = _sellerId },
            new() { Id = _item2Id, SellerId = _sellerId }
        };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult());
        _itemServiceMock.Setup(s => s.Get(query))
            .ReturnsAsync((items, 102, 2));

        //Act
        var actionResult = await _itemController.Get(query);

        //Assert
        actionResult.Should().BeOfType<OkObjectResult>()
            .Which.Value.Should().BeEquivalentTo(new ItemListResponse
            {
                Items = items.Select(i => i.ToResponse()).ToList(),
                TotalCount = 102,
                Page = 2,
                PageSize = PageSize.p50
            });

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _itemServiceMock.Verify(s => s.Get(query), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Get_GivenInvalidQuery_ThrowsValidationException()
    {
        //Arrange
        var query = new ItemGetRequest { PageSize = (PageSize)7 };

        _validatorGetMock.Setup(v => v.Validate(query))
            .Returns(new ValidationResult([new ValidationFailure(nameof(query.PageSize), "invalid value")]));

        //Act
        Func<Task> act = () => _itemController.Get(query);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorGetMock.Verify(v => v.Validate(query), Times.Once());
        _validatorGetMock.VerifyNoOtherCalls();
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenValidRequest_ReturnsCreatedWithAddResponse()
    {
        //Arrange
        var request = new ItemAddRequest
        {
            SellerId = _sellerId
        };

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _itemServiceMock.Setup(s => s.Add(It.Is<ItemModel>(m => m.SellerId == _sellerId)))
            .ReturnsAsync(_item1Id);

        //Act
        var actionResult = await _itemController.Add(request);

        //Assert
        actionResult.Should().BeOfType<CreatedAtActionResult>()
            .Which.Value.Should().BeEquivalentTo(new AddResponse { Id = _item1Id });

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _itemServiceMock.Verify(s => s.Add(It.Is<ItemModel>(m => m.SellerId == _sellerId)), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenValidRequest_ReturnsNoContent()
    {
        //Arrange
        var request = new ItemUpdateRequest
        {
            Id = _item1Id
        };

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _itemServiceMock.Setup(s => s.Update(It.Is<ItemModel>(m => m.Id == _item1Id)))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _itemController.Update(request);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _itemServiceMock.Verify(s => s.Update(It.Is<ItemModel>(m => m.Id == _item1Id)), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(null, Label = "no price lists the customer at the default price")]
    [InlineData(45.0, Label = "a price gives the customer its own price")]
    public async Task SetCustomer_GivenValidRequest_ReturnsNoContent(double? priceValue)
    {
        //Arrange
        decimal? price = (decimal?)priceValue;
        var request = new ItemCustomerRequest { Price = price };

        _validatorCustomerMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult());
        _itemServiceMock.Setup(s => s.SetCustomer(_item1Id, _customerId, price))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _itemController.SetCustomer(_item1Id, _customerId, request);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _validatorCustomerMock.Verify(v => v.Validate(request), Times.Once());
        _validatorCustomerMock.VerifyNoOtherCalls();
        _itemServiceMock.Verify(s => s.SetCustomer(_item1Id, _customerId, price), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task SetCustomer_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new ItemCustomerRequest { Price = 0m };

        _validatorCustomerMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Price), "invalid value")]));

        //Act
        Func<Task> act = () => _itemController.SetCustomer(_item1Id, _customerId, request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorCustomerMock.Verify(v => v.Validate(request), Times.Once());
        _validatorCustomerMock.VerifyNoOtherCalls();
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RemoveCustomer_GivenIds_ReturnsNoContent()
    {
        //Arrange
        _itemServiceMock.Setup(s => s.RemoveCustomer(_item1Id, _customerId))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _itemController.RemoveCustomer(_item1Id, _customerId);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _itemServiceMock.Verify(s => s.RemoveCustomer(_item1Id, _customerId), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Delete_GivenValidId_ReturnsNoContent()
    {
        //Arrange
        var id = Guid.NewGuid();

        _itemServiceMock.Setup(s => s.Delete(id))
            .Returns(Task.CompletedTask);

        //Act
        var actionResult = await _itemController.Delete(id);

        //Assert
        actionResult.Should().BeOfType<NoContentResult>();

        _itemServiceMock.Verify(s => s.Delete(id), Times.Once());
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Add_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new ItemAddRequest();

        _validatorAddMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Name), "invalid value")]));

        //Act
        Func<Task> act = () => _itemController.Add(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorAddMock.Verify(v => v.Validate(request), Times.Once());
        _validatorAddMock.VerifyNoOtherCalls();
        _itemServiceMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task Update_GivenInvalidRequest_ThrowsValidationException()
    {
        //Arrange
        var request = new ItemUpdateRequest();

        _validatorUpdateMock.Setup(v => v.Validate(request))
            .Returns(new ValidationResult([new ValidationFailure(nameof(request.Id), "invalid value")]));

        //Act
        Func<Task> act = () => _itemController.Update(request);

        //Assert
        await act.Should().ThrowAsync<ValidationException>();

        _validatorUpdateMock.Verify(v => v.Validate(request), Times.Once());
        _validatorUpdateMock.VerifyNoOtherCalls();
        _itemServiceMock.VerifyNoOtherCalls();
    }
}
