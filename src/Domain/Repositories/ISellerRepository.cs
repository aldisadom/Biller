using Domain.Entities;

namespace Domain.Repositories;

public interface ISellerRepository
{
    Task<SellerEntity?> Get(Guid id);
    Task<IEnumerable<SellerEntity>> Get(List<Guid> ids);
    Task<(IEnumerable<SellerEntity> Sellers, int TotalCount, int Page)> Get(Guid? userId, int page, int pageSize);
    Task<Guid> Add(SellerEntity seller);
    Task Update(SellerEntity seller);
    Task Delete(Guid id);
}
