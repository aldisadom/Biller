using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Requests.Seller;
using BillerContracts.Responses;
using BillerContracts.Responses.Seller;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Filters;
using Validators;
using WebAPI.SwaggerExamples.Seller;

namespace WebAPI.Controllers;

/// <summary>
/// This is a Seller controller
/// </summary>
[ApiController]
[Route("sellers")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
public class SellerController : ControllerBase
{
    private readonly ISellerService _sellerService;
    private readonly ILogger<SellerController> _logger;
    private readonly IValidator<SellerAddRequest> _validatorAdd;
    private readonly IValidator<SellerUpdateRequest> _validatorUpdate;
    private readonly IValidator<SellerGetRequest> _validatorGet;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="sellerService"></param>
    /// <param name="logger"></param>
    /// <param name="validatorAdd"></param>
    /// <param name="validatorUpdate"></param>
    /// <param name="validatorGet"></param>
    public SellerController(ISellerService sellerService, ILogger<SellerController> logger,
        IValidator<SellerAddRequest> validatorAdd, IValidator<SellerUpdateRequest> validatorUpdate,
        IValidator<SellerGetRequest> validatorGet)
    {
        _sellerService = sellerService;
        _logger = logger;

        _validatorAdd = validatorAdd;
        _validatorUpdate = validatorUpdate;
        _validatorGet = validatorGet;
    }

    /// <summary>
    /// Get one Seller
    /// </summary>
    /// <param name="id">Items unique ID</param>
    /// <returns>Seller data</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(SellerResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(SellerResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id)
    {
        SellerModel seller = await _sellerService.Get(id);

        SellerResponse sellerResponse = seller.ToResponse();

        return Ok(sellerResponse);
    }

    /// <summary>
    /// Gets one page of Sellers (default page 1, 25 per page) and their total count
    /// </summary>
    /// <param name="query">filtering and paging parameters</param>
    /// <returns>one page of Sellers</returns>
    [HttpGet]
    [ProducesResponseType(typeof(SellerListResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(SellerListResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get([FromQuery] SellerGetRequest query)
    {
        _validatorGet.CheckValidation(query);

        var (sellers, totalCount, page) = await _sellerService.Get(query);

        SellerListResponse sellerListResponse = new SellerListResponse
        {
            Sellers = sellers.Select(s => s.ToResponse()).ToList()
        }.WithPaging(query, totalCount, page);

        return Ok(sellerListResponse);
    }

    /// <summary>
    /// Add new Seller
    /// </summary>
    /// <param name="seller">Seller data to add</param>
    /// <returns></returns>
    [HttpPost]
    [ProducesResponseType(typeof(AddResponse), StatusCodes.Status201Created)]
    [SwaggerRequestExample(typeof(SellerAddRequest), typeof(SellerAddRequestExample))]
    public async Task<IActionResult> Add(SellerAddRequest seller)
    {
        _validatorAdd.CheckValidation(seller);

        SellerModel sellerModel = seller.ToModel();

        AddResponse addResponse = new()
        {
            Id = await _sellerService.Add(sellerModel),
        };
        return CreatedAtAction(nameof(Add), addResponse);
    }

    /// <summary>
    /// Update Seller
    /// </summary>
    /// <param name="seller">Seller data to update</param>
    /// <returns></returns>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [SwaggerRequestExample(typeof(SellerUpdateRequest), typeof(SellerUpdateRequestExample))]
    public async Task<IActionResult> Update(SellerUpdateRequest seller)
    {
        _validatorUpdate.CheckValidation(seller);

        SellerModel sellerModel = seller.ToModel();

        await _sellerService.Update(sellerModel);

        return NoContent();
    }

    /// <summary>
    /// Delete Seller
    /// </summary>
    /// <param name="id">Seller id to delete</param>
    /// <returns></returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _sellerService.Delete(id);

        return NoContent();
    }
}
