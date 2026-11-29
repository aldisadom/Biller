using BillerContracts.Responses.Item;
using Swashbuckle.AspNetCore.Filters;

namespace WebAPI.SwaggerExamples.Item;

/// <summary>
/// example
/// </summary>
public class ItemResponseExample : IExamplesProvider<ItemResponse>
{
    /// <summary>
    /// example
    /// </summary>
    /// <returns></returns>
    public ItemResponse GetExamples()
    {
        return new ItemResponse()
        {
            SellerId = Guid.NewGuid(),
            Id = Guid.NewGuid(),
            Name = "Iron throne",
            Price = 999999999999999m,
            Quantity = 1m,
            Version = 3,
            CustomersOnly = true,
            Customers =
            [
                new ItemCustomerResponse() { CustomerId = Guid.NewGuid(), Price = 45m },
                new ItemCustomerResponse() { CustomerId = Guid.NewGuid(), Price = 999999999999999m }
            ]
        };
    }
}
