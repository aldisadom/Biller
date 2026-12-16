using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Requests.Item;
using BillerContracts.Responses;
using BillerContracts.Responses.Item;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Filters;
using Validators;
using WebAPI.SwaggerExamples.Item;

namespace WebAPI.Controllers;

/// <summary>
/// This is a item controller
/// </summary>
[ApiController]
[Route("items")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
public class ItemController : ControllerBase
{
    private readonly IItemService _itemService;
    private readonly ILogger<ItemController> _logger;
    private readonly IValidator<ItemAddRequest> _validatorAdd;
    private readonly IValidator<ItemUpdateRequest> _validatorUpdate;
    private readonly IValidator<ItemGetRequest> _validatorGet;
    private readonly IValidator<ItemCustomerRequest> _validatorCustomer;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="itemService"></param>
    /// <param name="logger"></param>
    /// <param name="validatorAdd"></param>
    /// <param name="validatorUpdate"></param>
    /// <param name="validatorGet"></param>
    /// <param name="validatorCustomer"></param>
    public ItemController(IItemService itemService, ILogger<ItemController> logger,
        IValidator<ItemAddRequest> validatorAdd, IValidator<ItemUpdateRequest> validatorUpdate,
        IValidator<ItemGetRequest> validatorGet, IValidator<ItemCustomerRequest> validatorCustomer)
    {
        _itemService = itemService;
        _logger = logger;

        _validatorAdd = validatorAdd;
        _validatorUpdate = validatorUpdate;
        _validatorGet = validatorGet;
        _validatorCustomer = validatorCustomer;
    }

    /// <summary>
    /// Get one item, with the name and price of its default version or of the version asked for, and
    /// the customers listed on it, each with the price it gets: its own, else the default price
    /// </summary>
    /// <param name="id">Items unique ID</param>
    /// <param name="version">Version to get; the default version when empty</param>
    /// <returns>item data</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(ItemResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(ItemResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, [FromQuery] int? version = null)
    {
        ItemModel item = await _itemService.Get(id, version);

        ItemResponse itemResponse = item.ToResponse();

        return Ok(itemResponse);
    }

    /// <summary>
    /// Get every version of an item's name and price, oldest first; with a customer, each at that
    /// customer's price: its own at that version, else the version's
    /// </summary>
    /// <param name="id">Items unique ID</param>
    /// <param name="customerId">Customer whose prices to show; the item's own prices when empty</param>
    /// <returns>the item's versions</returns>
    [HttpGet("{id}/versions")]
    [ProducesResponseType(typeof(ItemVersionListResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(ItemVersionListResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetVersions(Guid id, [FromQuery] Guid? customerId = null)
    {
        IEnumerable<ItemVersionModel> versions = await _itemService.GetVersions(id, customerId);

        ItemVersionListResponse itemVersionListResponse = new()
        {
            ItemId = id,
            Versions = versions.Select(v => v.ToResponse()).ToList()
        };

        return Ok(itemVersionListResponse);
    }

    /// <summary>
    /// Gets one page of items (default page 1, 25 per page) and their total count. With a customer: the
    /// items of its seller that it can use, at its own prices. The list leaves the customers empty.
    /// </summary>
    /// <param name="query">filtering and paging parameters</param>
    /// <returns>one page of items</returns>
    [HttpGet]
    [ProducesResponseType(typeof(ItemListResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(ItemListResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get([FromQuery] ItemGetRequest query)
    {
        _validatorGet.CheckValidation(query);

        var (items, totalCount, page) = await _itemService.Get(query);

        ItemListResponse itemListResponse = new ItemListResponse
        {
            Items = items.Select(i => i.ToResponse()).ToList()
        }.WithPaging(query, totalCount, page);

        return Ok(itemListResponse);
    }

    /// <summary>
    /// Add new item
    /// </summary>
    /// <param name="item">item data to add</param>
    /// <returns></returns>
    [HttpPost]
    [ProducesResponseType(typeof(AddResponse), StatusCodes.Status201Created)]
    [SwaggerRequestExample(typeof(ItemAddRequest), typeof(ItemAddRequestExample))]
    public async Task<IActionResult> Add(ItemAddRequest item)
    {
        _validatorAdd.CheckValidation(item);
        ItemModel itemModel = item.ToModel();

        AddResponse addResponse = new()
        {
            Id = await _itemService.Add(itemModel),
        };
        return CreatedAtAction(nameof(Add), addResponse);
    }

    /// <summary>
    /// Update item
    /// </summary>
    /// <param name="item">item data to update</param>
    /// <returns></returns>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [SwaggerRequestExample(typeof(ItemUpdateRequest), typeof(ItemUpdateRequestExample))]
    public async Task<IActionResult> Update(ItemUpdateRequest item)
    {
        _validatorUpdate.CheckValidation(item);
        ItemModel itemModel = item.ToModel();

        await _itemService.Update(itemModel);

        return NoContent();
    }

    /// <summary>
    /// List a customer on an item. With a price, it is the customer's price at the item's current
    /// version, set once: 400 when it already has one there, or when an invoice of that customer
    /// already uses that version. Without a price the customer gets the default price from the current
    /// version on (400 while an invoice of it uses its price there)
    /// </summary>
    /// <param name="id">item id</param>
    /// <param name="customerId">customer id, of the item's seller</param>
    /// <param name="request">the customer's price</param>
    /// <returns></returns>
    [HttpPut("{id}/customers/{customerId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    [SwaggerRequestExample(typeof(ItemCustomerRequest), typeof(ItemCustomerRequestExample))]
    public async Task<IActionResult> SetCustomer(Guid id, Guid customerId, ItemCustomerRequest request)
    {
        _validatorCustomer.CheckValidation(request);

        await _itemService.SetCustomer(id, customerId, request.Price);

        return NoContent();
    }

    /// <summary>
    /// Remove a customer from an item, with its own price at the item's current version (400 while any
    /// invoice of that customer uses the item)
    /// </summary>
    /// <param name="id">item id</param>
    /// <param name="customerId">customer id</param>
    /// <returns></returns>
    [HttpDelete("{id}/customers/{customerId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveCustomer(Guid id, Guid customerId)
    {
        await _itemService.RemoveCustomer(id, customerId);

        return NoContent();
    }

    /// <summary>
    /// Delete item
    /// </summary>
    /// <param name="id">item id to delete</param>
    /// <returns></returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _itemService.Delete(id);

        return NoContent();
    }
}
