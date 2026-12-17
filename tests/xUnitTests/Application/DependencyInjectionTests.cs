using Application;
using Application.Helpers.PriceToWords;
using Application.Interfaces;
using Application.Models.Invoice.Documents;
using Application.Services;
using Domain.IOptions;
using Domain.Repositories;
using AwesomeAssertions;
using AwesomeAssertions.Execution;
using Infrastructure;
using Infrastructure.Repository;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using QuestPDF.Drawing;
using QuestPDF.Infrastructure;
using System.Data;

namespace xUnitTests.Application;

// QuestPDF's settings are process-wide: the classes that set or rely on them don't run in parallel
[Collection(QuestPdfCollection.Name)]
public class DependencyInjectionTests
{
    const string _dbConnectionString = "Host=db;Username=postgres;Password=postgres;Database=Data";

    private static readonly Dictionary<Type, (Type Implementation, ServiceLifetime Lifetime)> _expectedInfrastructureRegistrations = new()
    {
        [typeof(IDbConnection)] = (typeof(NpgsqlConnection), ServiceLifetime.Scoped),
        [typeof(IItemRepository)] = (typeof(ItemRepository), ServiceLifetime.Scoped),
        [typeof(ICustomerRepository)] = (typeof(CustomerRepository), ServiceLifetime.Scoped),
        [typeof(ISellerRepository)] = (typeof(SellerRepository), ServiceLifetime.Scoped),
        [typeof(ISeriesRepository)] = (typeof(SeriesRepository), ServiceLifetime.Scoped),
        [typeof(IInvoiceRepository)] = (typeof(InvoiceRepository), ServiceLifetime.Scoped),
        [typeof(IUserRepository)] = (typeof(UserRepository), ServiceLifetime.Scoped),
    };

    private static readonly Dictionary<Type, (Type Implementation, ServiceLifetime Lifetime)> _expectedApplicationRegistrations = new()
    {
        [typeof(IItemService)] = (typeof(ItemService), ServiceLifetime.Scoped),
        [typeof(ICustomerService)] = (typeof(CustomerService), ServiceLifetime.Scoped),
        [typeof(ISellerService)] = (typeof(SellerService), ServiceLifetime.Scoped),
        [typeof(ISeriesService)] = (typeof(SeriesService), ServiceLifetime.Scoped),
        [typeof(IUserService)] = (typeof(UserService), ServiceLifetime.Scoped),
        [typeof(IPasswordEncryptionService)] = (typeof(PasswordEncryptionService), ServiceLifetime.Scoped),
        [typeof(IInvoiceService)] = (typeof(InvoiceService), ServiceLifetime.Scoped),
        [typeof(IInvoiceDocumentFactory)] = (typeof(InvoiceDocumentFactory), ServiceLifetime.Singleton),
        [typeof(IPriceToWordsFactory)] = (typeof(PriceToWordsFactory), ServiceLifetime.Singleton),
    };

    private static void AssertRegistrations(IServiceCollection registered, IServiceProvider resolver,
        Dictionary<Type, (Type Implementation, ServiceLifetime Lifetime)> expected)
    {
        registered.Select(d => d.ServiceType).Should().BeEquivalentTo(expected.Keys,
            "only the expected services should be registered, each once");

        foreach (var (serviceType, (implementationType, lifetime)) in expected)
        {
            registered.Where(d => d.ServiceType == serviceType)
                .Should().AllSatisfy(d => d.Lifetime.Should().Be(lifetime, "{0} should be {1}", serviceType.Name, lifetime));

            resolver.GetService(serviceType)
                .Should().BeOfType(implementationType, "{0} should resolve to {1}", serviceType.Name, implementationType.Name);
        }
    }

    [Fact]
    public void AddInfrastructure_GivenConnectionString_RegistersExactlyAllRepositories()
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        var returnedServices = services.AddInfrastructure(_dbConnectionString);
        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        //Assert
        using var _ = new AssertionScope();

        returnedServices.Should().BeSameAs(services);
        AssertRegistrations(services, scope.ServiceProvider, _expectedInfrastructureRegistrations);
    }

    [Fact]
    public void AddInfrastructure_GivenConnectionStringWithoutGssSetting_RegistersConnectionWithGssEncryptionDisabled()
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        services.AddInfrastructure(_dbConnectionString);
        using var serviceProvider = services.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();
        IDbConnection connection = scope.ServiceProvider.GetRequiredService<IDbConnection>();

        //Assert
        NpgsqlConnectionStringBuilder actual = new(connection.ConnectionString);

        using var _ = new AssertionScope();

        actual.GssEncryptionMode.Should().Be(GssEncryptionMode.Disable);
        actual.Host.Should().Be("db");
        actual.Database.Should().Be("Data");
        actual.Username.Should().Be("postgres");
    }

    [Theory]
    [InlineData("Host=db;Database=Data;GSS Encryption Mode=Require", GssEncryptionMode.Require, Label = "explicit Require is kept")]
    [InlineData("Host=db;Database=Data;gss encryption mode=prefer", GssEncryptionMode.Prefer, Label = "explicit setting in another case is kept")]
    [InlineData("Host=db;Database=Data;GssEncryptionMode=Require", GssEncryptionMode.Require, Label = "explicit setting without spaces is kept")]
    public void WithoutGssEncryption_GivenConnectionString_ReturnsExpectedMode(string connectionString, GssEncryptionMode expected)
    {
        //Act
        string connectionStringWithoutGss = global::Infrastructure.DependencyInjection.WithoutGssEncryption(connectionString);

        //Assert
        new NpgsqlConnectionStringBuilder(connectionStringWithoutGss).GssEncryptionMode.Should().Be(expected);
    }

    [Fact]
    public void AddApplication_GivenServiceCollection_RegistersExactlyAllServices()
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        var returnedServices = services.AddApplication();

        // the services need the password options, the repositories and AddPdfGenerator's text checker to be resolved
        IServiceCollection resolvable = new ServiceCollection();
        resolvable.Configure<PasswordEncryption>(options => { options.Pepper = "pepper"; });
        resolvable.AddSingleton(RepoFonts.CalibriChecker);
        resolvable.AddInfrastructure(_dbConnectionString);
        foreach (var descriptor in services)
            resolvable.Add(descriptor);

        using var serviceProvider = resolvable.BuildServiceProvider();
        using var scope = serviceProvider.CreateScope();

        //Assert
        using var _ = new AssertionScope();

        returnedServices.Should().BeSameAs(services);
        AssertRegistrations(services, scope.ServiceProvider, _expectedApplicationRegistrations);
    }

    [Fact]
    public void AddPdfGenerator_GivenValidFontSettings_RegistersFonts()
    {
        //Arrange
        var services = new ServiceCollection();

        var fontSettings = Options.Create(new FontSettings
        {
            Fonts = [
                new FontSetting { Path = RepoFonts.CalibriPath }
                ]
        });

        //Act
        var returnedServices = services.AddPdfGenerator(fontSettings);

        //Assert
        using var _ = new AssertionScope();

        returnedServices.Should().BeSameAs(services);
        services.Should().ContainSingle(d => d.ServiceType == typeof(IDocumentTextChecker))
            .Which.Lifetime.Should().Be(ServiceLifetime.Singleton, "the font's characters are read once, at startup");
        // AddPdfGenerator is the only place the test process registers fonts (InvoiceDocumentFactoryTest
        // calls it too), and GetRegisteredFonts doesn't list system fonts.
        FontManager.GetRegisteredFonts().Should().Contain(f => string.Equals(f.FamilyName, InvoiceDocumentFont.Family, StringComparison.OrdinalIgnoreCase),
            "the documents use this font family");
        QuestPDF.Settings.License.Should().Be(LicenseType.Community);
        QuestPDF.Settings.UseSystemFonts.Should().BeFalse("only the registered fonts count, whatever the machine has");
        QuestPDF.Settings.ThrowOnMissingFontFamilies.Should().BeTrue("a missing font family fails the PDF");
        QuestPDF.Settings.ThrowOnMissingTextGlyphs.Should().BeTrue("a character the font can't draw fails the PDF");
        QuestPDF.Settings.EnableDetailedLayoutErrors.Should().BeFalse("layout errors must not log document text");
    }

    public static IEnumerable<TheoryDataRow<string[]>> GetRegisteredFamiliesTestData()
    {
        yield return new(["Lato", "Calibri"]) { Label = "family registered under another case passes" };
        yield return new(["calibri"]) { Label = "family registered with the same case passes" };
    }

    [Theory]
    [MemberData(nameof(GetRegisteredFamiliesTestData))]
    public void EnsureFontFamilyRegistered_GivenFamilyRegistered_DoesNotThrow(string[] registeredFamilies)
    {
        //Act
        Action act = () => DependencyInjectionInvoiceGeneration.EnsureFontFamilyRegistered(registeredFamilies, InvoiceDocumentFont.Family);

        //Assert
        act.Should().NotThrow();
    }

    public static IEnumerable<TheoryDataRow<string[]>> GetMissingFamilyTestData()
    {
        yield return new(["Lato", "Arial"]) { Label = "other families only throws" };
        yield return new([]) { Label = "no families throws" };
    }

    [Theory]
    [MemberData(nameof(GetMissingFamilyTestData))]
    public void EnsureFontFamilyRegistered_GivenFamilyMissing_ThrowsArgumentException(string[] registeredFamilies)
    {
        //Act
        Action act = () => DependencyInjectionInvoiceGeneration.EnsureFontFamilyRegistered(registeredFamilies, InvoiceDocumentFont.Family);

        //Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage($"*font family {InvoiceDocumentFont.Family} that the documents use*");
    }

    [Fact]
    public void AddPdfGenerator_GivenRequiredFamilyNotInFontFiles_ThrowsArgumentException()
    {
        //Arrange
        var services = new ServiceCollection();
        var fontSettings = Options.Create(new FontSettings
        {
            Fonts = [
                new FontSetting { Path = RepoFonts.CalibriPath }
            ]
        });

        //Act
        // A family no test registers: the process-wide registry may already hold the documents' family.
        Action act = () => services.AddPdfGenerator(fontSettings, "Winterfell Sans");

        //Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*font family Winterfell Sans that the documents use*");
    }

    [Fact]
    public void AddPdfGenerator_GivenNullOptions_ThrowsArgumentNullException()
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        Action act = () => services.AddPdfGenerator(null!);

        //Assert
        act.Should().Throw<ArgumentNullException>()
            .WithMessage("*Font settings cannot be null*");
    }

    [Theory]
    [InlineData(null, Label = "missing font path throws")]
    [InlineData("", Label = "empty font path throws")]
    public void AddPdfGenerator_GivenEmptyFontPath_ThrowsArgumentException(string? path)
    {
        //Arrange
        var services = new ServiceCollection();
        var fontSettings = Options.Create(new FontSettings
        {
            Fonts = [
                new FontSetting { Path = path! }
            ]
        });

        //Act
        Action act = () => services.AddPdfGenerator(fontSettings);

        //Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Font path cannot be null or empty*");
    }

    public static IEnumerable<TheoryDataRow<FontSettings>> GetFontSettingsTestData()
    {
        yield return new(null!) { Label = "font settings are null, throws" };
        yield return new(new FontSettings { Fonts = null! }) { Label = "font list is null, throws" };
        yield return new(new FontSettings { Fonts = [] }) { Label = "font list is empty, throws" };
    }

    [Theory]
    [MemberData(nameof(GetFontSettingsTestData))]
    public void AddPdfGenerator_GivenNoFonts_ThrowsArgumentException(FontSettings fontSettings)
    {
        //Arrange
        var services = new ServiceCollection();

        //Act
        Action act = () => services.AddPdfGenerator(Options.Create(fontSettings));

        //Assert
        act.Should().Throw<ArgumentException>()
            .WithMessage("*Font settings must contain at least one font*");
    }

    [Fact]
    public void AddPdfGenerator_GivenMissingFontFile_ThrowsWithFontPath()
    {
        //Arrange
        var services = new ServiceCollection();
        var fontSettings = new FontSettings
        {
            Fonts = [
                new FontSetting { Path = "nonexistent-path.ttf" }
                ]
        };

        //Act
        Action act = () => services.AddPdfGenerator(Options.Create(fontSettings));

        //Assert
        act.Should().Throw<FileNotFoundException>()
            .WithMessage("*Font file not found at path: nonexistent-path.ttf*");
    }
}
