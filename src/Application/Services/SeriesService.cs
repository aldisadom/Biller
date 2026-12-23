using Application.Interfaces;
using Application.MappingProfiles;
using Application.Models;
using BillerContracts.Requests.Series;
using Domain.Entities;
using Domain.Exceptions;
using Domain.Repositories;
using FluentValidation;

namespace Application.Services;

public class SeriesService : ISeriesService
{
    private readonly ISeriesRepository _seriesRepository;
    private readonly ISellerService _sellerService;

    public SeriesService(ISeriesRepository seriesRepository, ISellerService sellerService)
    {
        _seriesRepository = seriesRepository;
        _sellerService = sellerService;
    }

    public async Task<SeriesModel> Get(Guid id)
    {
        SeriesEntity seriesEntity = await _seriesRepository.Get(id)
            ?? throw new NotFoundException($"Invoice series:{id} not found");

        return seriesEntity.ToModel();
    }

    public async Task<(IEnumerable<SeriesModel> Series, int TotalCount, int Page)> Get(SeriesGetRequest query)
    {
        var (seriesEntities, totalCount, returnedPage) = await _seriesRepository.Get(query.SellerId, query.Page, (int)query.PageSize);

        return (seriesEntities.Select(s => s.ToModel()), totalCount, returnedPage);
    }

    public async Task<SeriesModel> GetForSeller(Guid id, Guid sellerId)
    {
        SeriesEntity? series = await _seriesRepository.Get(id);

        if (series is null || series.SellerId != sellerId)
            throw new ValidationException($"Series id {id} is invalid for seller id {sellerId}");

        return series.ToModel();
    }

    public async Task<Guid> Add(SeriesModel series)
    {
        await _sellerService.Get(series.SellerId);

        SeriesEntity seriesEntity = series.ToEntity();

        return await _seriesRepository.Add(seriesEntity);
    }

    public async Task Update(SeriesModel series)
    {
        SeriesModel stored = await Get(series.Id);
        series.SellerId = stored.SellerId;

        SeriesEntity seriesEntity = series.ToEntity();

        var (updated, maxInvoiceNumber) = await _seriesRepository.Update(seriesEntity)
            ?? throw new NotFoundException($"Invoice series:{series.Id} not found");
        if (updated)
            return;

        if (series.NextNumber <= maxInvoiceNumber)
            throw new ValidationException($"Next number must be greater than {maxInvoiceNumber}, the highest invoice number in series {stored.Name}");

        throw new ValidationException($"Series {stored.Name} has invoices, so its name can't be changed");
    }

    public async Task Delete(Guid id)
    {
        await Get(id);

        await _seriesRepository.Delete(id);
    }
}
