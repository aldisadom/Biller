namespace Domain.Entities;

public record ItemCustomerPriceEntity
{
    public int Version { get; set; }
    public decimal Price { get; set; }
}
