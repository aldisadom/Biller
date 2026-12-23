using Domain.Entities;

namespace Domain.Repositories;

public interface ISeriesRepository
{
    Task<SeriesEntity?> Get(Guid id);
    Task<(IEnumerable<SeriesEntity> Series, int TotalCount, int Page)> Get(Guid? sellerId, int page, int pageSize);
    Task<Guid> Add(SeriesEntity series);
    Task<(bool Updated, int MaxInvoiceNumber)?> Update(SeriesEntity series);
    Task Delete(Guid id);
}
