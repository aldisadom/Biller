using Application;
using Domain.IOptions;
using Infrastructure;
using Validators;
using WebAPI.BackgroundServices;

namespace WebAPI.Capabilities;

/// <summary>
/// Configure startup services 
/// </summary>
public static class StartupInjection
{
    /// <summary>
    /// Configure startup services 
    /// </summary>
    /// <param name="services"></param>
    /// <param name="configuration"></param>
    /// <returns></returns>
    /// <exception cref="InvalidOperationException"></exception>
    public static IServiceCollection ConfigureInjection(this IServiceCollection services, IConfiguration configuration)
    {
        string? dbConnectionString = configuration.GetConnectionString("PostgreConnection");
        if (string.IsNullOrEmpty(dbConnectionString))
            throw new InvalidOperationException("Postgre connection string not found");

        services.Configure<PasswordEncryption>(configuration.GetSection("PasswordEncryption"))
                .AddApplication()
                .AddInfrastructure(dbConnectionString)
                .AddPdfGenerator(configuration.GetSection("FontSettings").Get<FontSettings>())
                .AddValidations()
                .AddSingleton(TimeProvider.System)
                .AddHostedService<InvoiceOverdueJob>();

        return services;
    }
}
