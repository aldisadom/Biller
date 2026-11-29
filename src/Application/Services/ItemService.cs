using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Enums;
using BillerContracts.Requests.Item;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Repositories;
using FluentValidation;

namespace Application.Services;

public class ItemService : IItemService
{
    private readonly IItemRepository _itemRepository;
    private readonly ICustomerService _customerService;

    public ItemService(IItemRepository itemRepository, ICustomerService customerService)
    {
        _itemRepository = itemRepository;
        _customerService = customerService;
    }

    public async Task<ItemModel> Get(Guid id, int? version)
    {
        ItemEntity itemEntity = await _itemRepository.Get(id, version)
            ?? throw new NotFoundException(version is null
                ? $"Item:{id} not found"
                : $"Item:{id} version {version} not found");

        return itemEntity.ToModel();
    }

    public async Task<IEnumerable<ItemVersionModel>> GetVersions(Guid id, Guid? customerId)
    {
        List<ItemVersionEntity> versions = (await _itemRepository.GetVersions(id, customerId)).ToList();

        if (versions.Count == 0)
            throw new NotFoundException($"Item:{id} not found");

        return versions.Select(v => v.ToModel());
    }

    public async Task<(IEnumerable<ItemModel> Items, int TotalCount, int Page)> Get(ItemGetRequest? query)
    {
        int page = query?.Page ?? 1;
        var pageSize = query?.PageSize ?? PageSize.p25;

        var (itemEntities, totalCount, returnedPage) = await _itemRepository.Get(query?.SellerId, query?.CustomerId, page, (int)pageSize);

        return (itemEntities.Select(i => i.ToModel()), totalCount, returnedPage);
    }

    // The customer can use an invoice item when its item is of the customer's seller, the customer is
    // listed on it when it is customers-only, and the version is a default one or the customer's own.
    public async Task CheckForCustomer(List<InvoiceItemModel> invoiceItems, Guid customerId)
    {
        List<Guid> invalidIds = (await _itemRepository.GetIdsNotForCustomer(
            invoiceItems.Select(ii => ii.ItemId).ToArray(),
            invoiceItems.Select(ii => ii.Version).ToArray(),
            customerId)).ToList();

        if (invalidIds.Count != 0)
            throw new ValidationException($"Items id {string.Join(" ", invalidIds)} is invalid for customer id {customerId}");
    }

    public async Task SetCustomer(Guid id, Guid customerId, decimal? price)
    {
        ItemModel item = await Get(id, null);
        await _customerService.GetForSeller(customerId, item.SellerId);

        await _itemRepository.SetCustomer(id, customerId, price);
    }

    public async Task RemoveCustomer(Guid id, Guid customerId)
    {
        await Get(id, null);

        await _itemRepository.RemoveCustomer(id, customerId);
    }

    public async Task<Guid> Add(ItemModel item)
    {
        ItemEntity itemEntity = item.ToEntity();

        return await _itemRepository.Add(itemEntity);
    }

    public async Task Update(ItemModel item)
    {
        await Get(item.Id, null);

        ItemEntity itemEntity = item.ToEntity();

        await _itemRepository.Update(itemEntity);
    }

    public async Task Delete(Guid id)
    {
        await Get(id, null);

        await _itemRepository.Delete(id);
    }
}
