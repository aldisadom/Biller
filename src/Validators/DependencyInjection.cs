using BillerContracts.Requests.Customer;
using BillerContracts.Requests.Invoice;
using BillerContracts.Requests.Item;
using BillerContracts.Requests.Seller;
using BillerContracts.Requests.Series;
using BillerContracts.Requests.User;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Validators.Customer;
using Validators.Invoice;
using Validators.Item;
using Validators.Seller;
using Validators.Series;
using Validators.User;

namespace Validators;

public static class DependencyInjection
{
    public static IServiceCollection AddValidations(this IServiceCollection services)
    {
        services.AddScoped<IValidator<UserAddRequest>, UserAddValidator>();
        services.AddScoped<IValidator<UserUpdateRequest>, UserUpdateValidator>();
        services.AddScoped<IValidator<UserLoginRequest>, UserLoginValidator>();
        services.AddScoped<IValidator<UserGetRequest>, UserGetValidator>();

        services.AddScoped<IValidator<SellerAddRequest>, SellerAddValidator>();
        services.AddScoped<IValidator<SellerUpdateRequest>, SellerUpdateValidator>();
        services.AddScoped<IValidator<SellerGetRequest>, SellerGetValidator>();

        services.AddScoped<IValidator<SeriesAddRequest>, SeriesAddValidator>();
        services.AddScoped<IValidator<SeriesUpdateRequest>, SeriesUpdateValidator>();
        services.AddScoped<IValidator<SeriesGetRequest>, SeriesGetValidator>();

        services.AddScoped<IValidator<CustomerAddRequest>, CustomerAddValidator>();
        services.AddScoped<IValidator<CustomerUpdateRequest>, CustomerUpdateValidator>();
        services.AddScoped<IValidator<CustomerGetRequest>, CustomerGetValidator>();

        services.AddScoped<IValidator<ItemAddRequest>, ItemAddValidator>();
        services.AddScoped<IValidator<ItemUpdateRequest>, ItemUpdateValidator>();
        services.AddScoped<IValidator<ItemGetRequest>, ItemGetValidator>();
        services.AddScoped<IValidator<ItemCustomerRequest>, ItemCustomerValidator>();

        services.AddScoped<IValidator<InvoiceAddRequest>, InvoiceAddValidator>();
        services.AddScoped<IValidator<InvoiceGenerateRequest>, InvoiceGenerateValidator>();
        services.AddScoped<IValidator<InvoiceUpdateRequest>, InvoiceUpdateValidator>();
        services.AddScoped<IValidator<InvoiceUpdateStatusRequest>, InvoiceUpdateStatusValidator>();
        services.AddScoped<IValidator<InvoiceItemRequest>, InvoiceItemValidator>();
        services.AddScoped<IValidator<InvoiceGetRequest>, InvoiceGetValidator>();

        return services;
    }
}
