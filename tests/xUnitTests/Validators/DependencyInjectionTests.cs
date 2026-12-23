using BillerContracts.Requests.Customer;
using BillerContracts.Requests.Invoice;
using BillerContracts.Requests.Item;
using BillerContracts.Requests.Seller;
using BillerContracts.Requests.Series;
using BillerContracts.Requests.User;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Validators;
using Validators.Customer;
using Validators.Invoice;
using Validators.Item;
using Validators.Seller;
using Validators.Series;
using Validators.User;

namespace xUnitTests.Validators;

public class DependencyInjectionTests
{
    private static readonly Dictionary<Type, Type> _expectedRegistrations = new()
    {
        [typeof(IValidator<UserAddRequest>)] = typeof(UserAddValidator),
        [typeof(IValidator<UserUpdateRequest>)] = typeof(UserUpdateValidator),
        [typeof(IValidator<UserLoginRequest>)] = typeof(UserLoginValidator),
        [typeof(IValidator<UserGetRequest>)] = typeof(UserGetValidator),
        [typeof(IValidator<SellerAddRequest>)] = typeof(SellerAddValidator),
        [typeof(IValidator<SellerUpdateRequest>)] = typeof(SellerUpdateValidator),
        [typeof(IValidator<SellerGetRequest>)] = typeof(SellerGetValidator),
        [typeof(IValidator<SeriesAddRequest>)] = typeof(SeriesAddValidator),
        [typeof(IValidator<SeriesUpdateRequest>)] = typeof(SeriesUpdateValidator),
        [typeof(IValidator<SeriesGetRequest>)] = typeof(SeriesGetValidator),
        [typeof(IValidator<CustomerAddRequest>)] = typeof(CustomerAddValidator),
        [typeof(IValidator<CustomerUpdateRequest>)] = typeof(CustomerUpdateValidator),
        [typeof(IValidator<CustomerGetRequest>)] = typeof(CustomerGetValidator),
        [typeof(IValidator<ItemAddRequest>)] = typeof(ItemAddValidator),
        [typeof(IValidator<ItemUpdateRequest>)] = typeof(ItemUpdateValidator),
        [typeof(IValidator<ItemGetRequest>)] = typeof(ItemGetValidator),
        [typeof(IValidator<ItemCustomerRequest>)] = typeof(ItemCustomerValidator),
        [typeof(IValidator<InvoiceAddRequest>)] = typeof(InvoiceAddValidator),
        [typeof(IValidator<InvoiceGenerateRequest>)] = typeof(InvoiceGenerateValidator),
        [typeof(IValidator<InvoiceUpdateRequest>)] = typeof(InvoiceUpdateValidator),
        [typeof(IValidator<InvoiceUpdateStatusRequest>)] = typeof(InvoiceUpdateStatusValidator),
        [typeof(IValidator<InvoiceItemRequest>)] = typeof(InvoiceItemValidator),
        [typeof(IValidator<InvoiceGetRequest>)] = typeof(InvoiceGetValidator),
    };

    [Fact]
    public void AddValidations_GivenServiceCollection_RegistersExactlyAllValidators()
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        var returnedServices = services.AddValidations();

        // the validators need AddPdfGenerator's text checker to be resolved
        IServiceCollection resolvable = new ServiceCollection();
        resolvable.AddSingleton(RepoFonts.CalibriChecker);
        foreach (var descriptor in services)
            resolvable.Add(descriptor);

        using var serviceProvider = resolvable.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        //Assert
        using var _ = new AssertionScope();

        returnedServices.Should().BeSameAs(services);
        services.Select(d => d.ServiceType).Should().BeEquivalentTo(_expectedRegistrations.Keys,
            "AddValidations should register only the expected validators, each once");

        foreach (var (serviceType, implementationType) in _expectedRegistrations)
        {
            string request = serviceType.GenericTypeArguments[0].Name;

            services.Where(d => d.ServiceType == serviceType)
                .Should().AllSatisfy(d => d.Lifetime.Should().Be(ServiceLifetime.Scoped, "the {0} validator should be scoped", request));

            scope.ServiceProvider.GetService(serviceType)
                .Should().BeOfType(implementationType, "the {0} validator should resolve to {1}", request, implementationType.Name);
        }
    }
}
