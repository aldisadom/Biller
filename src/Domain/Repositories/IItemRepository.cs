using Domain.Entities;

namespace Domain.Repositories;

public interface IItemRepository
{
    Task<ItemEntity?> Get(Guid id, int? version);
    Task<IEnumerable<ItemVersionEntity>> GetVersions(Guid itemId, Guid? customerId);
    Task<IEnumerable<Guid>> GetIdsForCustomer(List<Guid> ids, Guid customerId);
    Task<ItemCustomerPriceCheckEntity?> GetCustomerPrice(Guid id, Guid customerId);
    Task<(IEnumerable<ItemEntity> Items, int TotalCount, int Page)> Get(Guid? sellerId, Guid? customerId, int page, int pageSize);
    Task<Guid> Add(ItemEntity item);
    Task<bool> Update(ItemEntity item);
    Task SetCustomer(Guid id, Guid customerId, decimal? price);
    Task RemoveCustomer(Guid id, Guid customerId);
    Task<bool> Delete(Guid id);
}
