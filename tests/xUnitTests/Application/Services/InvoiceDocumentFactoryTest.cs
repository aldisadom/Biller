using Application.Helpers.PriceToWords;
using Application.Models;
using Application.Services;
using BillerContracts.Enums;
using AwesomeAssertions;
using Domain.IOptions;
using Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using QuestPDF.Drawing.Exceptions;

namespace xUnitTests.Application.Services;

[Collection(QuestPdfCollection.Name)]
public class InvoiceDocumentFactoryTest
{
    private readonly Mock<IPriceToWordsFactory> _priceToWordsFactoryMock;
    private readonly Mock<IPriceToWords> _priceToWordsMock;

    private readonly InvoiceDocumentFactory _invoiceDocumentFactory;

    // Same font and QuestPDF settings as the app: the documents use the font family "calibri", and a
    // missing family or a character Calibri can't draw throws.
    static InvoiceDocumentFactoryTest()
    {
        new ServiceCollection().AddPdfGenerator(Options.Create(new FontSettings
        {
            Fonts = [new FontSetting { Path = RepoFonts.CalibriPath }]
        }));
    }

    public InvoiceDocumentFactoryTest()
    {
        _priceToWordsFactoryMock = new Mock<IPriceToWordsFactory>(MockBehavior.Strict);
        _priceToWordsMock = new Mock<IPriceToWords>(MockBehavior.Strict);

        _invoiceDocumentFactory = new InvoiceDocumentFactory(_priceToWordsFactoryMock.Object);
    }

    [Theory]
    [InlineData(DocumentType.Invoice, Language.LT, Label = "lithuanian invoice is returned from its first byte")]
    [InlineData(DocumentType.Invoice, Language.EN, Label = "english invoice is returned from its first byte")]
    [InlineData(DocumentType.JobDoneAct, Language.LT, Label = "lithuanian job done act is returned from its first byte")]
    [InlineData(DocumentType.JobDoneAct, Language.EN, Label = "english job done act is returned from its first byte")]
    public void GeneratePdf_GivenInvoice_ReturnsPdfFromStart(DocumentType documentType, Language languageCode)
    {
        //Arrange
        InvoiceModelFull invoice = new()
        {
            SeriesName = "WF",
            InvoiceNumber = 5,
            CreatedDate = new DateOnly(2026, 10, 1),
            DueDate = new DateOnly(2026, 10, 11),
            Items = [new() { Name = "Iron throne", Price = 10m, Quantity = 2 }],
            User = new() { Name = "Tyrion", LastName = "Lannister" },
            Seller = new() { CompanyName = "Lannister gold" },
            Customer = new() { CompanyName = "Winterfell" }
        };

        _priceToWordsFactoryMock.Setup(m => m.GetConverter(languageCode))
            .Returns(_priceToWordsMock.Object);
        _priceToWordsMock.Setup(m => m.Decode(20m))
            .Returns("twenty");

        //Act
        MemoryStream pdfStream = _invoiceDocumentFactory.GeneratePdf(documentType, languageCode, invoice);

        //Assert
        pdfStream.Position.Should().Be(0);
        byte[] header = new byte[5];
        pdfStream.Read(header, 0, header.Length);
        header.Should().Equal("%PDF-"u8.ToArray());

        _priceToWordsFactoryMock.Verify(m => m.GetConverter(languageCode), Times.Once());
        _priceToWordsMock.Verify(m => m.Decode(20m), Times.Once());
    }

    [Theory]
    [InlineData(DocumentType.Invoice, Language.LT, Label = "lithuanian letters and the euro sign render in the invoice")]
    [InlineData(DocumentType.JobDoneAct, Language.LT, Label = "lithuanian letters and the euro sign render in the job done act")]
    public void GeneratePdf_GivenLithuanianLetters_ReturnsPdf(DocumentType documentType, Language languageCode)
    {
        //Arrange
        const string letters = "ĄČĘĖĮŠŲŪŽ ąčęėįšųūž €";
        InvoiceModelFull invoice = new()
        {
            SeriesName = "WF",
            InvoiceNumber = 5,
            CreatedDate = new DateOnly(2026, 10, 1),
            DueDate = new DateOnly(2026, 10, 11),
            Items = [new() { Name = letters, Price = 10m, Quantity = 2 }],
            User = new() { Name = "Tyrion", LastName = "Lannister" },
            Seller = new() { CompanyName = letters },
            Customer = new() { CompanyName = "Winterfell" }
        };

        _priceToWordsFactoryMock.Setup(m => m.GetConverter(languageCode))
            .Returns(_priceToWordsMock.Object);
        _priceToWordsMock.Setup(m => m.Decode(20m))
            .Returns("dvidešimt");

        //Act
        MemoryStream pdfStream = _invoiceDocumentFactory.GeneratePdf(documentType, languageCode, invoice);

        //Assert
        pdfStream.Length.Should().BeGreaterThan(0);

        _priceToWordsFactoryMock.Verify(m => m.GetConverter(languageCode), Times.Once());
        _priceToWordsMock.Verify(m => m.Decode(20m), Times.Once());
    }

    [Theory]
    [InlineData(DocumentType.Invoice, "Dragon 🐉", Label = "emoji in an invoice item name throws")]
    [InlineData(DocumentType.Invoice, "Iron throne 鐵王座", Label = "chinese characters in an invoice item name throw")]
    [InlineData(DocumentType.JobDoneAct, "Dragon 🐉", Label = "emoji in a job done act item name throws")]
    public void GeneratePdf_GivenCharacterCalibriCannotDraw_ThrowsDocumentDrawingException(DocumentType documentType, string itemName)
    {
        //Arrange
        InvoiceModelFull invoice = new()
        {
            SeriesName = "WF",
            InvoiceNumber = 5,
            CreatedDate = new DateOnly(2026, 10, 1),
            DueDate = new DateOnly(2026, 10, 11),
            Items = [new() { Name = itemName, Price = 10m, Quantity = 2 }],
            User = new() { Name = "Tyrion", LastName = "Lannister" },
            Seller = new() { CompanyName = "Lannister gold" },
            Customer = new() { CompanyName = "Winterfell" }
        };

        _priceToWordsFactoryMock.Setup(m => m.GetConverter(Language.EN))
            .Returns(_priceToWordsMock.Object);
        _priceToWordsMock.Setup(m => m.Decode(20m))
            .Returns("twenty");

        //Act
        Action act = () => _invoiceDocumentFactory.GeneratePdf(documentType, Language.EN, invoice);

        //Assert
        act.Should().Throw<DocumentDrawingException>()
            .WithMessage("*Missing glyphs*");

        _priceToWordsFactoryMock.Verify(m => m.GetConverter(Language.EN), Times.Once());
        _priceToWordsMock.Verify(m => m.Decode(20m), Times.Once());
    }

    // The factory rejects the language or document type before it reads the invoice
    private static InvoiceModelFull EmptyInvoice() => new() { User = new(), Seller = new(), Customer = new() };

    [Fact]
    public void GeneratePdf_GivenUnknownLanguage_ThrowsNotSupportedException()
    {
        //Act
        Action act = () => _invoiceDocumentFactory.GeneratePdf(DocumentType.Invoice, (Language)99, EmptyInvoice());

        //Assert
        act.Should().Throw<NotSupportedException>()
            .WithMessage("Languge 99 is not supported");

        _priceToWordsFactoryMock.VerifyNoOtherCalls();
    }

    [Fact]
    public void GeneratePdf_GivenUnknownDocumentType_ThrowsNotSupportedException()
    {
        //Arrange
        _priceToWordsFactoryMock.Setup(m => m.GetConverter(Language.EN))
            .Returns(_priceToWordsMock.Object);

        //Act
        Action act = () => _invoiceDocumentFactory.GeneratePdf((DocumentType)99, Language.EN, EmptyInvoice());

        //Assert
        act.Should().Throw<NotSupportedException>()
            .WithMessage("Document type 99 is not supported");

        _priceToWordsFactoryMock.Verify(m => m.GetConverter(Language.EN), Times.Once());
        _priceToWordsMock.VerifyNoOtherCalls();
    }
}
