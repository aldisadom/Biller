using BillerContracts.Enums;
using Domain.Entities;

namespace Domain.Repositories
{
    public interface IInvoiceRepository
    {
        Task<Guid> Add(InvoiceEntity invoice);
        Task<bool> Delete(Guid id);
        Task<(IEnumerable<InvoiceEntity> Invoices, int TotalCount, int Page)> Get(Guid? userId, Guid? sellerId, Guid? customerId, int page, int pageSize);
        Task<InvoiceEntity?> Get(Guid id);
        Task<int> MarkOverdue(DateTime today);
        Task Update(InvoiceEntity invoice);
        Task<bool> UpdateStatus(Guid id, InvoiceStatus status);
    }
}
