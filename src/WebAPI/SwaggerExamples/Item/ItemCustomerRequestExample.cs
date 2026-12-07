using BillerContracts.Requests.Item;
using Swashbuckle.AspNetCore.Filters;

namespace WebAPI.SwaggerExamples.Item;

/// <summary>
/// example
/// </summary>
public class ItemCustomerRequestExample : IExamplesProvider<ItemCustomerRequest>
{
    /// <summary>
    /// example
    /// </summary>
    /// <returns></returns>
    public ItemCustomerRequest GetExamples()
    {
        return new ItemCustomerRequest()
        {
            Price = 45m
        };
    }
}
