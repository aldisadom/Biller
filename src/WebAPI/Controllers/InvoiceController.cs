using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Requests.Invoice;
using BillerContracts.Responses;
using BillerContracts.Responses.Invoice;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Swashbuckle.AspNetCore.Filters;
using Validators;
using WebAPI.SwaggerExamples.Invoice;

namespace WebAPI.Controllers;

/// <summary>
/// This is a invoice controller
/// </summary>
[ApiController]
[Route("invoices")]
[ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status500InternalServerError)]
public class InvoiceController : ControllerBase
{
    private readonly IInvoiceService _invoiceService;
    private readonly IValidator<InvoiceAddRequest> _validatorAdd;
    private readonly IValidator<InvoiceGenerateRequest> _validatorGenerate;
    private readonly IValidator<InvoiceUpdateRequest> _validatorUpdate;
    private readonly IValidator<InvoiceGetRequest> _validatorGet;
    private readonly IValidator<InvoiceUpdateStatusRequest> _validatorUpdateStatus;

    /// <summary>
    /// Constructor
    /// </summary>
    /// <param name="invoiceService"></param>
    /// <param name="validatorAdd"></param>
    /// <param name="validatorGenerate"></param>
    /// <param name="validatorUpdate"></param>
    /// <param name="validatorGet"></param>
    /// <param name="validatorUpdateStatus"></param>
    public InvoiceController(IInvoiceService invoiceService,
        IValidator<InvoiceAddRequest> validatorAdd, IValidator<InvoiceGenerateRequest> validatorGenerate,
        IValidator<InvoiceUpdateRequest> validatorUpdate, IValidator<InvoiceGetRequest> validatorGet,
        IValidator<InvoiceUpdateStatusRequest> validatorUpdateStatus)
    {
        _invoiceService = invoiceService;
        _validatorAdd = validatorAdd;
        _validatorGenerate = validatorGenerate;
        _validatorUpdate = validatorUpdate;
        _validatorGet = validatorGet;
        _validatorUpdateStatus = validatorUpdateStatus;
    }

    /// <summary>
    /// Get one invoice
    /// </summary>
    /// <param name="id">Invoices unique ID</param>
    /// <returns>invoice data</returns>
    [HttpGet("{id}")]
    [ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(InvoiceResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id)
    {
        InvoiceModelFull invoice = await _invoiceService.Get(id);

        InvoiceResponse invoiceResponse = invoice.ToResponse();

        return Ok(invoiceResponse);
    }

    /// <summary>
    /// Gets one page of invoices (default page 1, 25 per page) and their total count
    /// </summary>
    /// <param name="query">filtering and paging parameters</param>
    /// <returns>one page of invoices</returns>
    [HttpGet]
    [ProducesResponseType(typeof(InvoiceListResponse), StatusCodes.Status200OK)]
    [SwaggerResponseExample(StatusCodes.Status200OK, typeof(InvoiceListResponseExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Get([FromQuery] InvoiceGetRequest query)
    {
        _validatorGet.CheckValidation(query);

        var (invoices, totalCount, page) = await _invoiceService.Get(query);

        InvoiceListResponse invoiceListResponse = new InvoiceListResponse
        {
            Invoices = invoices.Select(i => i.ToResponse()).ToList()
        }.WithPaging(query, totalCount, page);

        return Ok(invoiceListResponse);
    }

    /// <summary>
    /// Create invoice
    /// </summary>
    /// <returns>Invoice file name</returns>
    [HttpPost]
    [SwaggerRequestExample(typeof(InvoiceAddRequest), typeof(InvoiceAddRequestExample))]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(InvoiceAddRequest invoiceDataRequest)
    {
        _validatorAdd.CheckValidation(invoiceDataRequest);
        InvoiceModel invoiceData = invoiceDataRequest.ToModel();

        AddResponse addResponse = new()
        {
            Id = await _invoiceService.Add(invoiceData),
        };
        return CreatedAtAction(nameof(Add), addResponse);
    }

    /// <summary>
    /// Get invoice pdf: the invoice (Invoice) or the job done act (JobDoneAct), in LT or EN
    /// </summary>
    /// <remarks>
    /// The file is named {series}-{number}.pdf, e.g. ABC-000005.pdf, for every document type and language.
    /// </remarks>
    /// <param name="query">Invoices ID, language and document type selection</param>
    /// <returns>invoice pdf</returns>
    [HttpPost("generate")]
    [ProducesResponseType(typeof(FileStreamResult), StatusCodes.Status200OK, "application/pdf")]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GeneratePDF([FromQuery] InvoiceGenerateRequest query)
    {
        _validatorGenerate.CheckValidation(query);
        var (stream, fileName) = await _invoiceService.GeneratePDF(query.Id, query.LanguageCode, query.DocumentType);

        return File(stream, "application/pdf", fileName);
    }

    /// <summary>
    /// Update invoice
    /// </summary>
    /// <remarks>Sets the status back to Created: the edited invoice has to be sent again. A Payed invoice stays Payed.</remarks>
    /// <param name="invoice">invoice data to update</param>
    /// <returns></returns>
    [HttpPut]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [SwaggerRequestExample(typeof(InvoiceUpdateRequest), typeof(InvoiceUpdateRequestExample))]
    public async Task<IActionResult> Update(InvoiceUpdateRequest invoice)
    {
        _validatorUpdate.CheckValidation(invoice);
        InvoiceModel invoiceData = invoice.ToModel();

        await _invoiceService.Update(invoiceData);

        return NoContent();
    }

    /// <summary>
    /// Delete invoice
    /// </summary>
    /// <param name="id">invoice id to delete</param>
    /// <returns></returns>
    [HttpDelete("{id}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(Guid id)
    {
        await _invoiceService.Delete(id);

        return NoContent();
    }


    ///<summary>
    /// Updates the status of an invoice.
    /// </summary>
    /// <param name="invoice">The invoice status update request.</param>
    /// <returns>No content if the update is successful.</returns>
    [HttpPut("update_status")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [SwaggerRequestExample(typeof(InvoiceUpdateStatusRequest), typeof(InvoiceUpdateStatusRequestExample))]
    public async Task<IActionResult> UpdateStatus(InvoiceUpdateStatusRequest invoice)
    {
        _validatorUpdateStatus.CheckValidation(invoice);
        await _invoiceService.UpdateStatus(invoice);

        return NoContent();
    }
}
