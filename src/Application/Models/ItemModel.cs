namespace Application.Models;

public record ItemModel
{
    public Guid Id { get; set; }
    public Guid SellerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public decimal Quantity { get; set; }
    public int Version { get; set; }
    public bool CustomersOnly { get; set; }
    public List<ItemCustomerModel> Customers { get; set; } = [];
}
