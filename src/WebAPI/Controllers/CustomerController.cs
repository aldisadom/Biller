using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Requests.Customer;
using BillerContracts.Responses;
using BillerContracts.Responses.Customer;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Filters;
using Validators;
using WebAPI.SwaggerExamples.Customer;

namespace WebAPI.Controllers;

/// <summary>
/// This is a Customer controller
/// </summary>
[ApiController]
[Route("customers")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
public class CustomerController : ControllerBase
{
    private readonly ICustomerService _customerService;
    private readonly ILogger<CustomerController> _logger;
    private readonly IValidator<CustomerAddRequest> _validatorAdd;
    private readonly IValidator<CustomerUpdateRequest> _validatorUpdate;
    private readonly IValidator<CustomerGetRequest> _validatorGet;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="customerService"></param>
    /// <param name="logger"></param>
    /// <param name="validatorAdd"></param>
    /// <param name="validatorUpdate"></param>
    /// <param name="validatorGet"></param>
    public CustomerController(ICustomerService customerService, ILogger<CustomerController> logger,
        IValidator<CustomerAddRequest> validatorAdd, IValidator<CustomerUpdateRequest> validatorUpdate,
        IValidator<CustomerGetRequest> validatorGet)
    {
        _customerService = customerService;
        _logger = logger;

        _validatorAdd = validatorAdd;
        _validatorUpdate = validatorUpdate;
        _validatorGet = validatorGet;
    }

    /// <summary>
    /// Get one Customer
    /// </summary>
    /// <param name="id">Items unique ID</param>
    /// <returns>Customer data</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(CustomerResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id)
    {
        CustomerModel customer = await _customerService.Get(id);

        CustomerResponse customerResponse = customer.ToResponse();

        return Ok(customerResponse);
    }

    /// <summary>
    /// Gets one page of Customers (default page 1, 25 per page) and their total count
    /// </summary>
    /// <param name="query">filtering and paging parameters</param>
    /// <returns>one page of Customers</returns>
    [HttpGet]
    [ProducesResponseType(typeof(CustomerListResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(CustomerListResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get([FromQuery] CustomerGetRequest query)
    {
        _validatorGet.CheckValidation(query);

        var (customers, totalCount, page) = await _customerService.Get(query);

        CustomerListResponse customerListResponse = new CustomerListResponse
        {
            Customers = customers.Select(c => c.ToResponse()).ToList()
        }.WithPaging(query, totalCount, page);

        return Ok(customerListResponse);
    }

    /// <summary>
    /// Add new Customer
    /// </summary>
    /// <param name="customer">Customer data to add</param>
    /// <returns></returns>
    [HttpPost]
    [ProducesResponseType(typeof(AddResponse), StatusCodes.Status201Created)]
    [SwaggerRequestExample(typeof(CustomerAddRequest), typeof(CustomerAddRequestExample))]
    public async Task<IActionResult> Add(CustomerAddRequest customer)
    {
        _validatorAdd.CheckValidation(customer);
        CustomerModel customerModel = customer.ToModel();

        AddResponse addResponse = new()
        {
            Id = await _customerService.Add(customerModel),
        };
        return CreatedAtAction(nameof(Add), addResponse);
    }

    /// <summary>
    /// Update Customer
    /// </summary>
    /// <param name="customer">Customer data to update</param>
    /// <returns></returns>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [SwaggerRequestExample(typeof(CustomerUpdateRequest), typeof(CustomerUpdateRequestExample))]
    public async Task<IActionResult> Update(CustomerUpdateRequest customer)
    {
        _validatorUpdate.CheckValidation(customer);
        CustomerModel customerModel = customer.ToModel();

        await _customerService.Update(customerModel);

        return NoContent();
    }

    /// <summary>
    /// Delete Customer
    /// </summary>
    /// <param name="id">Customer id to delete</param>
    /// <returns></returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _customerService.Delete(id);

        return NoContent();
    }
}
