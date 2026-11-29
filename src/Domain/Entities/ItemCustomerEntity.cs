namespace Domain.Entities;

public record ItemCustomerEntity
{
    public Guid CustomerId { get; set; }
    public decimal Price { get; set; }
}
