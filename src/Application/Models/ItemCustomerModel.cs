namespace Application.Models;

public record ItemCustomerModel
{
    public Guid CustomerId { get; set; }
    public decimal Price { get; set; }
    public List<ItemCustomerPriceModel> Prices { get; set; } = [];
}
