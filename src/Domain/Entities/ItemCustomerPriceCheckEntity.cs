namespace Domain.Entities;

public record ItemCustomerPriceCheckEntity
{
    public int Version { get; set; }
    public decimal? Price { get; set; }
    public bool InvoicesUse { get; set; }
    public bool InvoicesUseItem { get; set; }
}
