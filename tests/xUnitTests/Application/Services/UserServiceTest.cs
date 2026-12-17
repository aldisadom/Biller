using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using Application.Services;
using BillerContracts.Enums;
using BillerContracts.Requests.User;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Repositories;
using AwesomeAssertions;
using Moq;

namespace xUnitTests.Application.Services;

public class UserServiceTest
{
    private readonly Mock<IUserRepository> _userRepositoryMock;
    private readonly Mock<IPasswordEncryptionService> _passwordEncryptionServiceMock;
    private readonly UserService _userService;

    public UserServiceTest()
    {
        _userRepositoryMock = new Mock<IUserRepository>(MockBehavior.Strict);

        _passwordEncryptionServiceMock = new Mock<IPasswordEncryptionService>(MockBehavior.Strict);
        _userService = new UserService(_userRepositoryMock.Object, _passwordEncryptionServiceMock.Object);
    }

    [Fact]
    public async Task Login_GivenValidPassword_ReturnsToken()
    {
        //Arrange
        UserEntity user = new() { Email = "jon.snow@winterfell.com", Password = "ghost", Salt = "salt" };

        string expectedResult = "fakeToken";

        _userRepositoryMock.Setup(m => m.Get(user.Email))
                        .ReturnsAsync(user);

        _passwordEncryptionServiceMock.Setup(m => m.Encrypt(user.Password, user.Salt))
                        .Returns((user.Password, " "));

        UserModel userModel = user.ToModel();

        //Act
        string token = await _userService.Login(userModel);

        //Assert
        token.Should().BeEquivalentTo(expectedResult);

        _userRepositoryMock.Verify(m => m.Get(user.Email), Times.Once());
        _passwordEncryptionServiceMock.Verify(m => m.Encrypt(user.Password, user.Salt), Times.Once());
    }

    [Fact]
    public async Task Login_GivenInvalidUser_ThrowsUnauthorizedException()
    {
        //Arrange
        UserEntity user = new() { Email = "jon.snow@winterfell.com" };

        _userRepositoryMock.Setup(m => m.Get(user.Email))
                        .ReturnsAsync((UserEntity)null!);

        UserModel userModel = user.ToModel();

        //Act
        //Assert
        await _userService.Invoking(x => x.Login(userModel))
                            .Should().ThrowAsync<UnauthorizedAccessException>();

        _userRepositoryMock.Verify(m => m.Get(user.Email), Times.Once());
        _passwordEncryptionServiceMock.Verify(m => m.Encrypt(It.IsAny<string>(), It.IsAny<string>()), Times.Never());
    }

    [Fact]
    public async Task Login_GivenInvalidPassword_ThrowsUnauthorizedException()
    {
        //Arrange
        UserEntity user = new() { Email = "jon.snow@winterfell.com", Password = "ghost", Salt = "salt" };

        _userRepositoryMock.Setup(m => m.Get(user.Email))
                        .ReturnsAsync(user);

        _passwordEncryptionServiceMock.Setup(m => m.Encrypt(user.Password, user.Salt))
                        .Returns(("a", " "));

        UserModel userModel = user.ToModel();

        //Act
        //Assert
        await _userService.Invoking(x => x.Login(userModel))
                            .Should().ThrowAsync<UnauthorizedAccessException>();

        _userRepositoryMock.Verify(m => m.Get(user.Email), Times.Once());
        _passwordEncryptionServiceMock.Verify(m => m.Encrypt(user.Password, user.Salt), Times.Once());
    }

    [Fact]
    public async Task GetId_GivenValidId_ReturnsDTO()
    {
        //Arrange
        UserEntity user = new() { Id = Guid.NewGuid() };

        _userRepositoryMock.Setup(m => m.Get(user.Id))
                        .ReturnsAsync(user);

        UserModel expectedResult = user.ToModel();

        //Act
        UserModel returnedUser = await _userService.Get(user.Id);

        //Assert
        returnedUser.Should().BeEquivalentTo(expectedResult);

        _userRepositoryMock.Verify(m => m.Get(user.Id), Times.Once());
    }

    [Fact]
    public async Task GetId_GivenInvalidId_ThrowNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _userRepositoryMock.Setup(m => m.Get(id))
                        .ReturnsAsync((UserEntity)null!);

        //Act
        //Assert
        await _userService.Invoking(x => x.Get(id))
                            .Should().ThrowAsync<NotFoundException>();

        _userRepositoryMock.Verify(m => m.Get(id), Times.Once());
    }

    [Fact]
    public async Task GetIds_GivenIds_ReturnsTheirUsers()
    {
        //Arrange
        UserEntity tyrion = new() { Id = Guid.NewGuid(), Name = "Tyrion" };
        UserEntity sansa = new() { Id = Guid.NewGuid(), Name = "Sansa" };
        List<Guid> ids = [tyrion.Id, sansa.Id];

        _userRepositoryMock.Setup(m => m.Get(ids))
                        .ReturnsAsync([tyrion, sansa]);

        //Act
        List<UserModel> userModels = await _userService.Get(ids);

        //Assert
        userModels.Should().BeEquivalentTo(new List<UserModel>
        {
            new() { Id = tyrion.Id, Name = "Tyrion" },
            new() { Id = sansa.Id, Name = "Sansa" }
        });

        _userRepositoryMock.Verify(m => m.Get(ids), Times.Once());
    }

    public static IEnumerable<TheoryDataRow<UserGetRequest?, int, int>> GetQueryTestData()
    {
        yield return new(null, 1, 25) { Label = "no query reads the first 25 users" };
        yield return new(new UserGetRequest(), 1, 25) { Label = "empty query reads the first 25 users" };
        yield return new(new UserGetRequest { Page = 2, PageSize = PageSize.p50 }, 2, 50) { Label = "paging is passed to the repository" };
    }

    [Theory]
    [MemberData(nameof(GetQueryTestData))]
    public async Task Get_GivenQuery_PassesPagingToRepository(UserGetRequest? query, int page, int pageSize)
    {
        //Arrange
        List<UserEntity> userEntities = [new() { Id = Guid.NewGuid() }, new() { Id = Guid.NewGuid() }];

        _userRepositoryMock.Setup(m => m.Get(page, pageSize))
                        .ReturnsAsync((userEntities, 9, page));

        //Act
        var (users, totalCount, returnedPage) = await _userService.Get(query);

        //Assert
        users.Select(u => u.Id).Should().Equal(userEntities.Select(u => u.Id));
        totalCount.Should().Be(9);
        returnedPage.Should().Be(page);

        _userRepositoryMock.Verify(m => m.Get(page, pageSize), Times.Once());
    }

    [Fact]
    public async Task Get_GivenPagePastTheEnd_ReturnsPageTheRepositoryReturned()
    {
        //Arrange
        UserGetRequest query = new() { Page = 5 };
        List<UserEntity> userEntities = [new() { Id = Guid.NewGuid() }];

        _userRepositoryMock.Setup(m => m.Get(5, 25))
                        .ReturnsAsync((userEntities, 4, 1));

        //Act
        var (users, totalCount, returnedPage) = await _userService.Get(query);

        //Assert
        users.Select(u => u.Id).Should().Equal(userEntities.Select(u => u.Id));
        totalCount.Should().Be(4);
        returnedPage.Should().Be(1);

        _userRepositoryMock.Verify(m => m.Get(5, 25), Times.Once());
    }

    [Fact]
    public async Task Add_GivenValidId_ReturnsGuid()
    {
        //Arrange
        UserModel user = new() { Id = Guid.NewGuid(), Password = "ghost" };

        UserEntity userEntity = user.ToEntity();
        userEntity.Salt = " ";
        _userRepositoryMock.Setup(m => m.Add(userEntity))
                                 .ReturnsAsync(user.Id);

        _passwordEncryptionServiceMock.Setup(m => m.Encrypt(user.Password, null))
                                .Returns((user.Password, " "));

        //Act
        Guid addedUserId = await _userService.Add(user);

        //Assert
        addedUserId.Should().Be(user.Id);

        _userRepositoryMock.Verify(m => m.Add(userEntity), Times.Once());
        _passwordEncryptionServiceMock.Verify(m => m.Encrypt(user.Password, null), Times.Once());
    }

    [Fact]
    public async Task Update_GivenExistingId_UpdatesRepository()
    {
        //Arrange
        UserModel user = new() { Id = Guid.NewGuid() };

        UserEntity userEntity = user.ToEntity();

        _userRepositoryMock.Setup(m => m.Update(userEntity))
                        .Returns(Task.CompletedTask);

        _userRepositoryMock.Setup(m => m.Get(userEntity.Id))
                                .ReturnsAsync(userEntity);

        //Act
        //Assert
        await _userService.Invoking(x => x.Update(user))
                                        .Should().NotThrowAsync<Exception>();

        _userRepositoryMock.Verify(m => m.Get(user.Id), Times.Once());
        _userRepositoryMock.Verify(m => m.Update(userEntity), Times.Once());
    }

    [Fact]
    public async Task Update_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        UserModel user = new() { Id = Guid.NewGuid() };

        _userRepositoryMock.Setup(m => m.Get(user.Id))
                        .ReturnsAsync((UserEntity)null!);

        //Act
        //Assert
        await _userService.Invoking(x => x.Update(user))
                            .Should().ThrowAsync<NotFoundException>();

        _userRepositoryMock.Verify(m => m.Get(user.Id), Times.Once());
        _userRepositoryMock.Verify(m => m.Update(It.IsAny<UserEntity>()), Times.Never());
    }

    [Fact]
    public async Task Delete_GivenValidId_DeletesFromRepository()
    {
        //Arrange
        UserEntity user = new() { Id = Guid.NewGuid() };

        _userRepositoryMock.Setup(m => m.Delete(user.Id))
                        .Returns(Task.CompletedTask);

        _userRepositoryMock.Setup(m => m.Get(user.Id))
                        .ReturnsAsync(user);

        //Act
        //Assert
        await _userService.Invoking(x => x.Delete(user.Id))
                            .Should().NotThrowAsync<Exception>();

        _userRepositoryMock.Verify(m => m.Get(user.Id), Times.Once());
        _userRepositoryMock.Verify(m => m.Delete(user.Id), Times.Once());
    }

    [Fact]
    public async Task Delete_GivenInvalidId_ThrowsNotFoundException()
    {
        //Arrange
        Guid id = Guid.NewGuid();

        _userRepositoryMock.Setup(m => m.Get(id))
                        .ReturnsAsync((UserEntity)null!);

        //Act
        //Assert
        await _userService.Invoking(x => x.Delete(id))
                            .Should().ThrowAsync<NotFoundException>();

        _userRepositoryMock.Verify(m => m.Get(id), Times.Once());
        _userRepositoryMock.Verify(m => m.Delete(It.IsAny<Guid>()), Times.Never());
    }
}
