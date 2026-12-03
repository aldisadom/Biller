using Application.MappingProfiles;
using Application.Models;
using AwesomeAssertions;
using BillerContracts.Requests.Item;
using Domain.Entities;
using static xUnitTests.Application.MappingProfiles.MappingTestHelper;

namespace xUnitTests.Application.MappingProfiles;

public class ItemMappingProfileTest
{
    [Fact]
    public void ToEntity_GivenModel_MapsAllPropertiesButVersion()
    {
        //Arrange
        var from = new ItemModel
        {
            Id = Guid.NewGuid(),
            SellerId = Guid.NewGuid(),
            Name = "ItemName",
            Quantity = 66,
            Price = 123.67M,
            Version = 3,
            CustomersOnly = true,
            Customers = [new() { CustomerId = Guid.NewGuid(), Price = 45m }]
        };

        //Act
        var to = from.ToEntity();

        //Assert
        HashSet<string> ignoreProperties = ["Version", "Customers"];
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ignoreProperties);
        to.Customers.Should().BeEquivalentTo(from.Customers);

        // A write never carries a version: the repository numbers them
        to.Version.Should().Be(0);
    }

    [Fact]
    public void ToModel_GivenEntity_MapsAllProperties()
    {
        //Arrange
        var from = new ItemEntity
        {
            Id = Guid.NewGuid(),
            SellerId = Guid.NewGuid(),
            Name = "ItemName",
            Quantity = 66,
            Price = 123.67M,
            Version = 3,
            CustomersOnly = true,
            Customers = [new() { CustomerId = Guid.NewGuid(), Price = 45m }]
        };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ["Customers"]);
        to.Customers.Should().BeEquivalentTo(from.Customers);
    }

    [Fact]
    public void ToModel_GivenAddRequest_MapsAllProperties()
    {
        //Arrange
        var from = new ItemAddRequest
        {
            SellerId = Guid.NewGuid(),
            Name = "ItemName",
            Quantity = 66,
            Price = 123.67M,
            CustomersOnly = true
        };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.UsedAllFrom);
    }

    [Fact]
    public void ToModel_GivenUpdateRequest_MapsAllProperties()
    {
        //Arrange
        var from = new ItemUpdateRequest
        {
            Id = Guid.NewGuid(),
            Name = "ItemName",
            Quantity = 66,
            Price = 123.67M,
            CustomersOnly = true
        };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.UsedAllFrom);
    }

    [Fact]
    public void ToResponse_GivenModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemModel
        {
            Id = Guid.NewGuid(),
            SellerId = Guid.NewGuid(),
            Name = "ItemName",
            Quantity = 66,
            Price = 123.67M,
            Version = 3,
            CustomersOnly = true,
            Customers = [new() { CustomerId = Guid.NewGuid(), Price = 45m }]
        };

        //Act
        var to = from.ToResponse();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ["Customers"]);
        to.Customers.Should().BeEquivalentTo(from.Customers);
    }

    [Fact]
    public void ToEntity_GivenCustomerModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerModel { CustomerId = Guid.NewGuid(), Price = 45m, Prices = [new() { Version = 2, Price = 45m }] };

        //Act
        var to = from.ToEntity();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ["Prices"]);
        to.Prices.Should().BeEquivalentTo(from.Prices);
    }

    [Fact]
    public void ToModel_GivenCustomerEntity_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerEntity { CustomerId = Guid.NewGuid(), Price = 45m, Prices = [new() { Version = 2, Price = 45m }] };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ["Prices"]);
        to.Prices.Should().BeEquivalentTo(from.Prices);
    }

    [Fact]
    public void ToResponse_GivenCustomerModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerModel { CustomerId = Guid.NewGuid(), Price = 45m, Prices = [new() { Version = 2, Price = 45m }] };

        //Act
        var to = from.ToResponse();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo, ["Prices"]);
        to.Prices.Should().BeEquivalentTo(from.Prices);
    }

    [Fact]
    public void ToEntity_GivenCustomerPriceModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerPriceModel { Version = 2, Price = 45m };

        //Act
        var to = from.ToEntity();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo);
    }

    [Fact]
    public void ToModel_GivenCustomerPriceEntity_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerPriceEntity { Version = 2, Price = 45m };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo);
    }

    [Fact]
    public void ToResponse_GivenCustomerPriceModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemCustomerPriceModel { Version = 2, Price = 45m };

        //Act
        var to = from.ToResponse();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo);
    }

    [Fact]
    public void ToModel_GivenVersionEntity_MapsAllProperties()
    {
        //Arrange
        var from = new ItemVersionEntity
        {
            Version = 3,
            Name = "ItemName",
            Price = 123.67M,
            ChangedDate = new DateTime(2026, 11, 10, 14, 30, 0, DateTimeKind.Utc)
        };

        //Act
        var to = from.ToModel();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo);
    }

    [Fact]
    public void ToResponse_GivenVersionModel_MapsAllProperties()
    {
        //Arrange
        var from = new ItemVersionModel
        {
            Version = 3,
            Name = "ItemName",
            Price = 123.67M,
            ChangedDate = new DateTime(2026, 11, 10, 14, 30, 0, DateTimeKind.Utc)
        };

        //Act
        var to = from.ToResponse();

        //Assert
        MappingTestHelper.TestMapp(from, to, MapStyle.MappedAllTo);
    }
}
