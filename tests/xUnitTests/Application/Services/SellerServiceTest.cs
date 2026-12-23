using Application.MappingProfiles;
using Application.Models;
using Application.Services;
using BillerContracts.Enums;
using BillerContracts.Requests.Seller;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Repositories;
using AwesomeAssertions;
using Moq;

namespace xUnitTests.Application.Services;

public class SellerServiceTest
{
    private readonly Mock<ISellerRepository> _sellerRepositoryMock;
    private readonly SellerService _sellerService;

    public SellerServiceTest()
    {
        _sellerRepositoryMock = new Mock<ISellerRepository>(MockBehavior.Strict);

        _sellerService = new SellerService(_sellerRepositoryMock.Object);
    }

    [Fact]
    public async Task GetId_GivenValidId_ReturnsDTO()
    {
        //Arrange
        SellerEntity seller = new() { Id = Guid.NewGuid() };

        _sellerRepositoryMock.Setup(m => m.Get(seller.Id))
                        .ReturnsAsync(seller);

        SellerModel expectedResult = seller.ToModel();

        //Act
        SellerModel sellerModel = await _sellerService.Get(seller.Id);

        //Assert
        sellerModel.Should().BeEquivalentTo(expectedResult);

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
    }

    [Fact]
    public async Task GetId_GivenInvalidId_ThrowNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _sellerRepositoryMock.Setup(m => m.Get(id))
                        .ReturnsAsync((SellerEntity)null!);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.Get(id))
                            .Should().ThrowAsync<NotFoundException>();

        _sellerRepositoryMock.Verify(m => m.Get(id), Times.Once());
    }

    [Fact]
    public async Task GetIds_GivenIds_ReturnsTheirSellers()
    {
        //Arrange
        SellerEntity lannister = new() { Id = Guid.NewGuid(), CompanyName = "Lannister gold" };
        SellerEntity tyrell = new() { Id = Guid.NewGuid(), CompanyName = "Tyrell roses" };
        List<Guid> ids = [lannister.Id, tyrell.Id];

        _sellerRepositoryMock.Setup(m => m.Get(ids))
                        .ReturnsAsync([lannister, tyrell]);

        //Act
        List<SellerModel> sellerModels = await _sellerService.Get(ids);

        //Assert
        sellerModels.Should().BeEquivalentTo(new List<SellerModel>
        {
            new() { Id = lannister.Id, CompanyName = "Lannister gold" },
            new() { Id = tyrell.Id, CompanyName = "Tyrell roses" }
        });

        _sellerRepositoryMock.Verify(m => m.Get(ids), Times.Once());
    }

    [Fact]
    public async Task GetForUser_GivenUsersSeller_ReturnsSeller()
    {
        //Arrange
        SellerEntity seller = new() { Id = Guid.NewGuid(), UserId = Guid.NewGuid() };

        _sellerRepositoryMock.Setup(m => m.Get(seller.Id))
                        .ReturnsAsync(seller);

        //Act
        SellerModel sellerModel = await _sellerService.GetForUser(seller.Id, seller.UserId);

        //Assert
        sellerModel.Should().BeEquivalentTo(seller.ToModel());

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
    }

    [Fact]
    public async Task GetForUser_GivenAnotherUsersSeller_ThrowsValidationException()
    {
        //Arrange
        SellerEntity seller = new() { Id = Guid.NewGuid(), UserId = Guid.NewGuid() };
        Guid userId = Guid.NewGuid();

        _sellerRepositoryMock.Setup(m => m.Get(seller.Id))
                        .ReturnsAsync(seller);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.GetForUser(seller.Id, userId))
                            .Should().ThrowAsync<FluentValidation.ValidationException>()
                            .WithMessage($"Seller id {seller.Id} is invalid for user id {userId}");

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
    }

    [Fact]
    public async Task GetForUser_GivenUnknownSeller_ThrowsValidationException()
    {
        //Arrange
        Guid id = Guid.NewGuid();
        Guid userId = Guid.NewGuid();

        _sellerRepositoryMock.Setup(m => m.Get(id))
                        .ReturnsAsync((SellerEntity)null!);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.GetForUser(id, userId))
                            .Should().ThrowAsync<FluentValidation.ValidationException>()
                            .WithMessage($"Seller id {id} is invalid for user id {userId}");

        _sellerRepositoryMock.Verify(m => m.Get(id), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<SellerGetRequest?, Guid?, int, int>> GetQueryTestData()
    {
        Guid userId = Guid.NewGuid();

        yield return new(null, null, 1, 25) { Label = "no query reads the first 25 sellers of all users" };
        yield return new(new SellerGetRequest(), null, 1, 25) { Label = "empty query reads the first 25 sellers of all users" };
        yield return new(new SellerGetRequest { UserId = userId, Page = 2, PageSize = PageSize.p50 }, userId, 2, 50) { Label = "user filter and paging are passed to the repository" };
    }

    [Theory]
    [MemberData(nameof(GetQueryTestData))]
    public async Task Get_GivenQuery_PassesFilterToRepository(SellerGetRequest? query, Guid? userId, int page, int pageSize)
    {
        //Arrange
        List<SellerEntity> sellerEntities = [new() { Id = Guid.NewGuid() }, new() { Id = Guid.NewGuid() }];

        _sellerRepositoryMock.Setup(m => m.Get(userId, page, pageSize))
                        .ReturnsAsync((sellerEntities, 9, page));

        //Act
        var (sellers, totalCount, returnedPage) = await _sellerService.Get(query);

        //Assert
        sellers.Select(s => s.Id).Should().Equal(sellerEntities.Select(s => s.Id));
        totalCount.Should().Be(9);
        returnedPage.Should().Be(page);

        _sellerRepositoryMock.Verify(m => m.Get(userId, page, pageSize), Times.Once());
    }

    [Fact]
    public async Task Get_GivenPagePastTheEnd_ReturnsPageTheRepositoryReturned()
    {
        //Arrange
        SellerGetRequest query = new() { Page = 5 };
        List<SellerEntity> sellerEntities = [new() { Id = Guid.NewGuid() }];

        _sellerRepositoryMock.Setup(m => m.Get(null, 5, 25))
                        .ReturnsAsync((sellerEntities, 4, 1));

        //Act
        var (sellers, totalCount, returnedPage) = await _sellerService.Get(query);

        //Assert
        sellers.Select(s => s.Id).Should().Equal(sellerEntities.Select(s => s.Id));
        totalCount.Should().Be(4);
        returnedPage.Should().Be(1);

        _sellerRepositoryMock.Verify(m => m.Get(null, 5, 25), Times.Once());
    }

    [Fact]
    public async Task Add_GivenValidId_ReturnsGuid()
    {
        //Arrange
        SellerModel seller = new() { Id = Guid.NewGuid() };

        SellerEntity sellerEntity = seller.ToEntity();

        _sellerRepositoryMock.Setup(m => m.Add(sellerEntity))
                                 .ReturnsAsync(seller.Id);

        //Act
        Guid addedSellerId = await _sellerService.Add(seller);

        //Assert
        addedSellerId.Should().Be(seller.Id);

        _sellerRepositoryMock.Verify(m => m.Add(sellerEntity), Times.Once());
    }

    [Fact]
    public async Task Update_GivenExistingId_UpdatesRepository()
    {
        //Arrange
        SellerModel seller = new() { Id = Guid.NewGuid() };

        SellerEntity sellerEntity = seller.ToEntity();

        _sellerRepositoryMock.Setup(m => m.Update(sellerEntity))
                        .Returns(Task.CompletedTask);

        _sellerRepositoryMock.Setup(m => m.Get(sellerEntity.Id))
                                .ReturnsAsync(sellerEntity);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.Update(seller))
                                        .Should().NotThrowAsync<Exception>();

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
        _sellerRepositoryMock.Verify(m => m.Update(sellerEntity), Times.Once());
    }

    [Fact]
    public async Task Update_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        SellerModel seller = new() { Id = Guid.NewGuid() };

        _sellerRepositoryMock.Setup(m => m.Get(seller.Id))
                        .ReturnsAsync((SellerEntity)null!);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.Update(seller))
                            .Should().ThrowAsync<NotFoundException>();

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
        _sellerRepositoryMock.Verify(m => m.Update(It.IsAny<SellerEntity>()), Times.Never());
    }

    [Fact]
    public async Task Delete_GivenValidId_DeletesFromRepository()
    {
        //Arrange
        SellerEntity seller = new() { Id = Guid.NewGuid() };

        _sellerRepositoryMock.Setup(m => m.Delete(seller.Id))
                        .Returns(Task.CompletedTask);

        _sellerRepositoryMock.Setup(m => m.Get(seller.Id))
                        .ReturnsAsync(seller);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.Delete(seller.Id))
                            .Should().NotThrowAsync<Exception>();

        _sellerRepositoryMock.Verify(m => m.Get(seller.Id), Times.Once());
        _sellerRepositoryMock.Verify(m => m.Delete(seller.Id), Times.Once());
    }

    [Fact]
    public async Task Delete_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _sellerRepositoryMock.Setup(m => m.Get(id))
                        .ReturnsAsync((SellerEntity)null!);

        //Act
        //Assert
        await _sellerService.Invoking(x => x.Delete(id))
                            .Should().ThrowAsync<NotFoundException>();

        _sellerRepositoryMock.Verify(m => m.Get(id), Times.Once());
        _sellerRepositoryMock.Verify(m => m.Delete(It.IsAny<Guid>()), Times.Never());
    }
}
