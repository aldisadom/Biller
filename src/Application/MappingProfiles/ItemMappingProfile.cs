using Application.Models;
using BillerContracts.Requests.Item;
using BillerContracts.Responses.Item;
using Domain.Entities;

namespace Application.MappingProfiles;

public static class ItemModelExtensions
{
    // No Version: it is read only. ItemRepository.Add writes version 1, and Update the next number
    // when the name or price changes. Customers are mapped too; the repository ignores them on add and update.
    public static ItemEntity ToEntity(this ItemModel from)
    {
        return new ItemEntity
        {
            Id = from.Id,
            SellerId = from.SellerId,
            Name = from.Name,
            Price = from.Price,
            Quantity = from.Quantity,
            CustomersOnly = from.CustomersOnly,
            Customers = from.Customers.Select(c => c.ToEntity()).ToList()
        };
    }

    public static ItemModel ToModel(this ItemEntity from)
    {
        return new ItemModel
        {
            Id = from.Id,
            SellerId = from.SellerId,
            Name = from.Name,
            Price = from.Price,
            Quantity = from.Quantity,
            Version = from.Version,
            CustomersOnly = from.CustomersOnly,
            Customers = from.Customers.Select(c => c.ToModel()).ToList()
        };
    }

    public static ItemModel ToModel(this ItemAddRequest from)
    {
        return new ItemModel
        {
            SellerId = from.SellerId,
            Name = from.Name,
            Price = from.Price,
            Quantity = from.Quantity,
            CustomersOnly = from.CustomersOnly
        };
    }

    public static ItemModel ToModel(this ItemUpdateRequest from)
    {
        return new ItemModel
        {
            Id = from.Id,
            Name = from.Name,
            Price = from.Price,
            Quantity = from.Quantity,
            CustomersOnly = from.CustomersOnly
        };
    }

    public static ItemResponse ToResponse(this ItemModel from)
    {
        return new ItemResponse
        {
            Id = from.Id,
            SellerId = from.SellerId,
            Name = from.Name,
            Price = from.Price,
            Quantity = from.Quantity,
            Version = from.Version,
            CustomersOnly = from.CustomersOnly,
            Customers = from.Customers.Select(c => c.ToResponse()).ToList()
        };
    }

    public static ItemCustomerEntity ToEntity(this ItemCustomerModel from)
    {
        return new ItemCustomerEntity
        {
            CustomerId = from.CustomerId,
            Price = from.Price,
            Prices = from.Prices.Select(p => p.ToEntity()).ToList()
        };
    }

    public static ItemCustomerModel ToModel(this ItemCustomerEntity from)
    {
        return new ItemCustomerModel
        {
            CustomerId = from.CustomerId,
            Price = from.Price,
            Prices = from.Prices.Select(p => p.ToModel()).ToList()
        };
    }

    public static ItemCustomerResponse ToResponse(this ItemCustomerModel from)
    {
        return new ItemCustomerResponse
        {
            CustomerId = from.CustomerId,
            Price = from.Price,
            Prices = from.Prices.Select(p => p.ToResponse()).ToList()
        };
    }

    public static ItemCustomerPriceEntity ToEntity(this ItemCustomerPriceModel from)
    {
        return new ItemCustomerPriceEntity
        {
            Version = from.Version,
            Price = from.Price
        };
    }

    public static ItemCustomerPriceModel ToModel(this ItemCustomerPriceEntity from)
    {
        return new ItemCustomerPriceModel
        {
            Version = from.Version,
            Price = from.Price
        };
    }

    public static ItemCustomerPriceResponse ToResponse(this ItemCustomerPriceModel from)
    {
        return new ItemCustomerPriceResponse
        {
            Version = from.Version,
            Price = from.Price
        };
    }

    public static ItemVersionModel ToModel(this ItemVersionEntity from)
    {
        return new ItemVersionModel
        {
            Version = from.Version,
            Name = from.Name,
            Price = from.Price,
            ChangedDate = from.ChangedDate
        };
    }

    public static ItemVersionResponse ToResponse(this ItemVersionModel from)
    {
        return new ItemVersionResponse
        {
            Version = from.Version,
            Name = from.Name,
            Price = from.Price,
            ChangedDate = from.ChangedDate
        };
    }
}
