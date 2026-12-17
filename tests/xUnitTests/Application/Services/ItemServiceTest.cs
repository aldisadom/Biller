using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using Application.Services;
using BillerContracts.Enums;
using BillerContracts.Requests.Item;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Repositories;
using AwesomeAssertions;
using Moq;

namespace xUnitTests.Application.Services;

public class ItemServiceTest
{
    private readonly Mock<IItemRepository> _itemRepositoryMock;
    private readonly Mock<ICustomerService> _customerServiceMock;
    private readonly ItemService _itemService;

    public ItemServiceTest()
    {
        _itemRepositoryMock = new Mock<IItemRepository>(MockBehavior.Strict);
        _customerServiceMock = new Mock<ICustomerService>(MockBehavior.Strict);

        _itemService = new ItemService(_itemRepositoryMock.Object, _customerServiceMock.Object);
    }

    // A record compares its Customers list by reference, so the entity ToEntity builds never equals
    // the expected one. This matches on every other property; the mapping test covers Customers.
    private static ItemEntity SameAs(ItemEntity expected)
    {
        return It.Is<ItemEntity>(e => IsSame(e, expected));
    }

    private static bool IsSame(ItemEntity actual, ItemEntity expected) =>
        actual with { Customers = expected.Customers } == expected;

    [Fact]
    public async Task GetId_GivenValidId_ReturnsDTOWithListedCustomers()
    {
        //Arrange
        Guid customerId = Guid.NewGuid();
        ItemEntity item = new()
        {
            Id = Guid.NewGuid(),
            Customers = [new() { CustomerId = customerId, Price = 45m }, new() { CustomerId = Guid.NewGuid(), Price = 50m }]
        };

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null))
                        .ReturnsAsync(item);

        ItemModel expectedResult = item.ToModel();

        //Act
        ItemModel itemModel = await _itemService.Get(item.Id, null);

        //Assert
        itemModel.Should().BeEquivalentTo(expectedResult);
        itemModel.Customers.Select(c => c.Price).Should().Equal(45m, 50m);

        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
    }

    [Fact]
    public async Task GetId_GivenInvalidId_ThrowNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(id, null))
                        .ReturnsAsync((ItemEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.Get(id, null))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{id} not found");

        _itemRepositoryMock.Verify(m => m.Get(id, null), Times.Once());
    }

    [Fact]
    public async Task GetIdVersion_GivenExistingVersion_ReturnsThatVersion()
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), Version = 2, Name = "Iron throne", Price = 50m };

        _itemRepositoryMock.Setup(m => m.Get(item.Id, 2))
                        .ReturnsAsync(item);

        //Act
        ItemModel itemModel = await _itemService.Get(item.Id, 2);

        //Assert
        itemModel.Should().BeEquivalentTo(item.ToModel());

        _itemRepositoryMock.Verify(m => m.Get(item.Id, 2), Times.Once());
    }

    [Fact]
    public async Task GetIdVersion_GivenUnknownVersion_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(id, 99))
                        .ReturnsAsync((ItemEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.Get(id, 99))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{id} version 99 not found");

        _itemRepositoryMock.Verify(m => m.Get(id, 99), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<Guid?>> GetVersionsCustomerTestData()
    {
        yield return new(null) { Label = "no customer asks for every version" };
        yield return new(Guid.NewGuid()) { Label = "a customer asks for every version at its prices" };
    }

    [Theory]
    [MemberData(nameof(GetVersionsCustomerTestData))]
    public async Task GetVersions_GivenItemWithVersions_ReturnsThemInRepositoryOrder(Guid? customerId)
    {
        //Arrange
        Guid id = Guid.NewGuid();
        List<ItemVersionEntity> versions = [new() { Version = 1, Price = 50m }, new() { Version = 2, Price = 45m }];

        _itemRepositoryMock.Setup(m => m.GetVersions(id, customerId))
                        .ReturnsAsync(versions);

        //Act
        var itemVersions = await _itemService.GetVersions(id, customerId);

        //Assert
        itemVersions.Select(v => v.Version).Should().Equal(1, 2);
        itemVersions.Select(v => v.Price).Should().Equal(50m, 45m);

        _itemRepositoryMock.Verify(m => m.GetVersions(id, customerId), Times.Once());
    }

    [Fact]
    public async Task GetVersions_GivenUnknownItem_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.GetVersions(id, null))
                        .ReturnsAsync((List<ItemVersionEntity>)[]);

        //Act
        //Assert
        await _itemService.Invoking(x => x.GetVersions(id, null))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{id} not found");

        _itemRepositoryMock.Verify(m => m.GetVersions(id, null), Times.Once());
    }

    [Fact]
    public async Task CheckForCustomer_GivenCustomersItems_DoesNotThrow()
    {
        //Arrange
        Guid customerId = Guid.NewGuid();
        List<Guid> itemIds = [Guid.NewGuid(), Guid.NewGuid()];

        _itemRepositoryMock.Setup(m => m.GetIdsForCustomer(It.Is<List<Guid>>(ids => ids.SequenceEqual(itemIds)), customerId))
                        .ReturnsAsync(itemIds);

        //Act
        //Assert
        await _itemService.Invoking(x => x.CheckForCustomer(itemIds, customerId))
                            .Should().NotThrowAsync();

        _itemRepositoryMock.Verify(m => m.GetIdsForCustomer(It.Is<List<Guid>>(ids => ids.SequenceEqual(itemIds)), customerId), Times.Once());
    }

    [Fact]
    public async Task CheckForCustomer_GivenItemsNotTheCustomers_ThrowsValidationExceptionNamingEach()
    {
        //Arrange
        Guid customerId = Guid.NewGuid();
        Guid otherThroneId = Guid.NewGuid();
        Guid swordId = Guid.NewGuid();
        Guid unknownId = Guid.NewGuid();
        List<Guid> itemIds = [otherThroneId, swordId, unknownId];

        _itemRepositoryMock.Setup(m => m.GetIdsForCustomer(It.Is<List<Guid>>(ids => ids.SequenceEqual(itemIds)), customerId))
                        .ReturnsAsync([swordId]);

        //Act
        //Assert
        await _itemService.Invoking(x => x.CheckForCustomer(itemIds, customerId))
                            .Should().ThrowAsync<FluentValidation.ValidationException>()
                            .WithMessage($"Items id {otherThroneId} {unknownId} is invalid for customer id {customerId}");

        _itemRepositoryMock.Verify(m => m.GetIdsForCustomer(It.Is<List<Guid>>(ids => ids.SequenceEqual(itemIds)), customerId), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<decimal?, decimal?, bool>> GetAllowedSetCustomerTestData()
    {
        yield return new(45m, null, false) { Label = "a first price at the current version, no invoice uses it, is set" };
        yield return new(null, null, true) { Label = "no price and none set only lists the customer, even while invoices use the version" };
        yield return new(null, 45m, false) { Label = "no price deletes a set price no invoice uses" };
    }

    [Theory]
    [MemberData(nameof(GetAllowedSetCustomerTestData))]
    public async Task SetCustomer_GivenAllowedPriceChange_SetsCustomerOnRepository(decimal? price, decimal? setPrice, bool invoicesUse)
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null)).ReturnsAsync(item);
        _customerServiceMock.Setup(m => m.GetForSeller(customerId, item.SellerId)).ReturnsAsync(new CustomerModel { Id = customerId });
        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(item.Id, customerId))
                        .ReturnsAsync(new ItemCustomerPriceCheckEntity { Version = 3, Price = setPrice, InvoicesUse = invoicesUse });
        _itemRepositoryMock.Setup(m => m.SetCustomer(item.Id, customerId, price)).Returns(Task.CompletedTask);

        //Act
        await _itemService.SetCustomer(item.Id, customerId, price);

        //Assert
        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
        _customerServiceMock.Verify(m => m.GetForSeller(customerId, item.SellerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(item.Id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.SetCustomer(item.Id, customerId, price), Times.Once());
    }

    [Fact]
    public async Task SetCustomer_GivenItemsOwnPrice_SetsItAsAnOverride()
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), SellerId = Guid.NewGuid(), Price = 55m };
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null)).ReturnsAsync(item);
        _customerServiceMock.Setup(m => m.GetForSeller(customerId, item.SellerId)).ReturnsAsync(new CustomerModel { Id = customerId });
        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(item.Id, customerId))
                        .ReturnsAsync(new ItemCustomerPriceCheckEntity { Version = 3 });
        _itemRepositoryMock.Setup(m => m.SetCustomer(item.Id, customerId, 55m)).Returns(Task.CompletedTask);

        //Act
        await _itemService.SetCustomer(item.Id, customerId, 55m);

        //Assert
        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(item.Id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.SetCustomer(item.Id, customerId, 55m), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<decimal?, decimal?, bool, bool>> GetRefusedSetCustomerTestData()
    {
        yield return new(40m, 45m, false, true) { Label = "a second price at the same version is refused as already set" };
        yield return new(40m, 45m, true, true) { Label = "a second price is refused as already set even while invoices use it" };
        yield return new(45m, null, true, false) { Label = "a first price is refused while an invoice of the customer uses the version" };
        yield return new(null, 45m, true, false) { Label = "deleting a price an invoice of the customer uses is refused" };
    }

    [Theory]
    [MemberData(nameof(GetRefusedSetCustomerTestData))]
    public async Task SetCustomer_GivenPriceThatWouldChangeAnInvoice_ThrowsValidationException(decimal? price, decimal? setPrice, bool invoicesUse, bool alreadySet)
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
        Guid customerId = Guid.NewGuid();
        string expectedMessage = alreadySet
            ? $"Customer id {customerId} already has a price for item {item.Id} version 3"
            : $"Customer id {customerId} invoices use item {item.Id} version 3";

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null)).ReturnsAsync(item);
        _customerServiceMock.Setup(m => m.GetForSeller(customerId, item.SellerId)).ReturnsAsync(new CustomerModel { Id = customerId });
        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(item.Id, customerId))
                        .ReturnsAsync(new ItemCustomerPriceCheckEntity { Version = 3, Price = setPrice, InvoicesUse = invoicesUse });

        //Act
        //Assert
        await _itemService.Invoking(x => x.SetCustomer(item.Id, customerId, price))
                            .Should().ThrowAsync<FluentValidation.ValidationException>().WithMessage(expectedMessage);

        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(item.Id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.SetCustomer(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<decimal?>()), Times.Never());
    }

    [Fact]
    public async Task SetCustomer_GivenItemGoneBeforePriceRead_ThrowsNotFoundException()
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null)).ReturnsAsync(item);
        _customerServiceMock.Setup(m => m.GetForSeller(customerId, item.SellerId)).ReturnsAsync(new CustomerModel { Id = customerId });
        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(item.Id, customerId)).ReturnsAsync((ItemCustomerPriceCheckEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.SetCustomer(item.Id, customerId, 45m))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{item.Id} not found");

        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(item.Id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.SetCustomer(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<decimal?>()), Times.Never());
    }

    [Fact]
    public async Task SetCustomer_GivenUnknownItem_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(id, null)).ReturnsAsync((ItemEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.SetCustomer(id, customerId, 45m))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{id} not found");

        _itemRepositoryMock.Verify(m => m.Get(id, null), Times.Once());
        _customerServiceMock.Verify(m => m.GetForSeller(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never());
        _itemRepositoryMock.Verify(m => m.SetCustomer(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<decimal?>()), Times.Never());
    }

    [Fact]
    public async Task SetCustomer_GivenCustomerOfAnotherSeller_ThrowsValidationException()
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid(), SellerId = Guid.NewGuid() };
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null)).ReturnsAsync(item);
        _customerServiceMock.Setup(m => m.GetForSeller(customerId, item.SellerId))
                        .ThrowsAsync(new FluentValidation.ValidationException($"Customer id {customerId} is invalid for seller id {item.SellerId}"));

        //Act
        //Assert
        await _itemService.Invoking(x => x.SetCustomer(item.Id, customerId, 45m))
                            .Should().ThrowAsync<FluentValidation.ValidationException>();

        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
        _customerServiceMock.Verify(m => m.GetForSeller(customerId, item.SellerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never());
        _itemRepositoryMock.Verify(m => m.SetCustomer(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<decimal?>()), Times.Never());
    }

    public static IEnumerable<TheoryDataRow<decimal?>> GetAllowedRemoveCustomerTestData()
    {
        yield return new((decimal?)null) { Label = "a customer without a price and without invoices of the item is unlisted" };
        yield return new(45m) { Label = "a customer with a price and without invoices of the item is unlisted" };
    }

    [Theory]
    [MemberData(nameof(GetAllowedRemoveCustomerTestData))]
    public async Task RemoveCustomer_GivenNoInvoicesOfTheItem_RemovesCustomerOnRepository(decimal? setPrice)
    {
        //Arrange
        Guid id = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(id, customerId))
                        .ReturnsAsync(new ItemCustomerPriceCheckEntity { Version = 3, Price = setPrice });
        _itemRepositoryMock.Setup(m => m.RemoveCustomer(id, customerId)).Returns(Task.CompletedTask);

        //Act
        await _itemService.RemoveCustomer(id, customerId);

        //Assert
        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.RemoveCustomer(id, customerId), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<decimal?, bool>> GetRefusedRemoveCustomerTestData()
    {
        yield return new((decimal?)null, false) { Label = "a customer without a price whose invoice uses an older version stays listed" };
        yield return new((decimal?)null, true) { Label = "a customer without a price whose invoice uses the current version stays listed" };
        yield return new(45m, true) { Label = "a customer whose invoice uses its price stays listed" };
    }

    [Theory]
    [MemberData(nameof(GetRefusedRemoveCustomerTestData))]
    public async Task RemoveCustomer_GivenInvoicesOfTheItem_ThrowsValidationException(decimal? setPrice, bool invoicesUseCurrentVersion)
    {
        //Arrange
        Guid id = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(id, customerId))
                        .ReturnsAsync(new ItemCustomerPriceCheckEntity { Version = 3, Price = setPrice, InvoicesUse = invoicesUseCurrentVersion, InvoicesUseItem = true });

        //Act
        //Assert
        await _itemService.Invoking(x => x.RemoveCustomer(id, customerId))
                            .Should().ThrowAsync<FluentValidation.ValidationException>()
                            .WithMessage($"Customer id {customerId} invoices use item {id}");

        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.RemoveCustomer(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never());
    }

    [Fact]
    public async Task RemoveCustomer_GivenUnknownItem_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.GetCustomerPrice(id, customerId)).ReturnsAsync((ItemCustomerPriceCheckEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.RemoveCustomer(id, customerId))
                            .Should().ThrowAsync<NotFoundException>().WithMessage($"Item:{id} not found");

        _itemRepositoryMock.Verify(m => m.GetCustomerPrice(id, customerId), Times.Once());
        _itemRepositoryMock.Verify(m => m.RemoveCustomer(It.IsAny<Guid>(), It.IsAny<Guid>()), Times.Never());
    }

    public static IEnumerable<TheoryDataRow<ItemGetRequest?, Guid?, Guid?, int, int>> GetQueryTestData()
    {
        Guid sellerId = Guid.NewGuid();
        Guid customerId = Guid.NewGuid();

        yield return new(null, null, null, 1, 25) { Label = "no query reads the first 25 items of all sellers" };
        yield return new(new ItemGetRequest(), null, null, 1, 25) { Label = "empty query reads the first 25 items of all sellers" };
        yield return new(new ItemGetRequest { SellerId = sellerId }, sellerId, null, 1, 25) { Label = "seller filter is passed to the repository" };
        yield return new(new ItemGetRequest { CustomerId = customerId }, null, customerId, 1, 25) { Label = "customer filter is passed to the repository" };
        yield return new(new ItemGetRequest { SellerId = sellerId, CustomerId = customerId, Page = 2, PageSize = PageSize.p50 }, sellerId, customerId, 2, 50) { Label = "both filters and paging are passed to the repository" };
    }

    [Theory]
    [MemberData(nameof(GetQueryTestData))]
    public async Task Get_GivenQuery_PassesFilterToRepository(ItemGetRequest? query, Guid? sellerId, Guid? customerId, int page, int pageSize)
    {
        //Arrange
        List<ItemEntity> itemEntities = [new() { Id = Guid.NewGuid() }, new() { Id = Guid.NewGuid() }];

        _itemRepositoryMock.Setup(m => m.Get(sellerId, customerId, page, pageSize))
                        .ReturnsAsync((itemEntities, 9, page));

        //Act
        var (items, totalCount, returnedPage) = await _itemService.Get(query);

        //Assert
        items.Select(i => i.Id).Should().Equal(itemEntities.Select(i => i.Id));
        totalCount.Should().Be(9);
        returnedPage.Should().Be(page);

        _itemRepositoryMock.Verify(m => m.Get(sellerId, customerId, page, pageSize), Times.Once());
    }

    [Fact]
    public async Task Get_GivenPagePastTheEnd_ReturnsPageTheRepositoryReturned()
    {
        //Arrange
        ItemGetRequest query = new() { Page = 5 };
        List<ItemEntity> itemEntities = [new() { Id = Guid.NewGuid() }];

        _itemRepositoryMock.Setup(m => m.Get(null, null, 5, 25))
                        .ReturnsAsync((itemEntities, 4, 1));

        //Act
        var (items, totalCount, returnedPage) = await _itemService.Get(query);

        //Assert
        items.Select(i => i.Id).Should().Equal(itemEntities.Select(i => i.Id));
        totalCount.Should().Be(4);
        returnedPage.Should().Be(1);

        _itemRepositoryMock.Verify(m => m.Get(null, null, 5, 25), Times.Once());
    }

    [Fact]
    public async Task Add_GivenValidItem_ReturnsGuidAndSavesNoVersion()
    {
        //Arrange
        ItemModel item = new() { SellerId = Guid.NewGuid(), Name = "Iron throne", Price = 12m, Quantity = 2, Version = 3, CustomersOnly = true };

        // The repository writes version 1 itself
        ItemEntity expectedEntity = new() { SellerId = item.SellerId, Name = "Iron throne", Price = 12m, Quantity = 2, CustomersOnly = true };
        Guid newId = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Add(SameAs(expectedEntity)))
                                 .ReturnsAsync(newId);

        //Act
        Guid addedItemId = await _itemService.Add(item);

        //Assert
        addedItemId.Should().Be(newId);

        _itemRepositoryMock.Verify(m => m.Add(SameAs(expectedEntity)), Times.Once());
    }

    [Fact]
    public async Task Update_GivenExistingId_UpdatesRepositoryWithNoVersion()
    {
        //Arrange
        ItemModel item = new() { Id = Guid.NewGuid(), Name = "Iron throne", Price = 12m, Quantity = 2, Version = 3, CustomersOnly = true };

        // The repository adds the next version itself, when the name or price changed
        ItemEntity expectedEntity = new() { Id = item.Id, Name = "Iron throne", Price = 12m, Quantity = 2, CustomersOnly = true };

        _itemRepositoryMock.Setup(m => m.Update(SameAs(expectedEntity)))
                        .Returns(Task.CompletedTask);

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null))
                                .ReturnsAsync(new ItemEntity { Id = item.Id });

        //Act
        //Assert
        await _itemService.Invoking(x => x.Update(item))
                                        .Should().NotThrowAsync<Exception>();

        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
        _itemRepositoryMock.Verify(m => m.Update(SameAs(expectedEntity)), Times.Once());
    }

    [Fact]
    public async Task Update_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        ItemModel item = new() { Id = Guid.NewGuid() };

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null))
                        .ReturnsAsync((ItemEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.Update(item))
                            .Should().ThrowAsync<NotFoundException>();

        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
        _itemRepositoryMock.Verify(m => m.Update(It.IsAny<ItemEntity>()), Times.Never());
    }

    [Fact]
    public async Task Delete_GivenValidId_DeletesFromRepository()
    {
        //Arrange
        ItemEntity item = new() { Id = Guid.NewGuid() };

        _itemRepositoryMock.Setup(m => m.Delete(item.Id))
                        .Returns(Task.CompletedTask);

        _itemRepositoryMock.Setup(m => m.Get(item.Id, null))
                        .ReturnsAsync(item);

        //Act
        //Assert
        await _itemService.Invoking(x => x.Delete(item.Id))
                            .Should().NotThrowAsync<Exception>();

        _itemRepositoryMock.Verify(m => m.Get(item.Id, null), Times.Once());
        _itemRepositoryMock.Verify(m => m.Delete(item.Id), Times.Once());
    }

    [Fact]
    public async Task Delete_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _itemRepositoryMock.Setup(m => m.Get(id, null))
                        .ReturnsAsync((ItemEntity)null!);

        //Act
        //Assert
        await _itemService.Invoking(x => x.Delete(id))
                            .Should().ThrowAsync<NotFoundException>();

        _itemRepositoryMock.Verify(m => m.Get(id, null), Times.Once());
        _itemRepositoryMock.Verify(m => m.Delete(It.IsAny<Guid>()), Times.Never());
    }
}
