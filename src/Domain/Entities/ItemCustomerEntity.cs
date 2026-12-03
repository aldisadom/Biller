namespace Domain.Entities;

public record ItemCustomerEntity
{
    public Guid CustomerId { get; set; }
    public decimal Price { get; set; }
    public List<ItemCustomerPriceEntity> Prices { get; set; } = [];
}
