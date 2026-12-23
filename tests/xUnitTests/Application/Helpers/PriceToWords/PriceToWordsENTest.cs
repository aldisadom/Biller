using Application.Helpers.NumberToWords;
using Application.Helpers.PriceToWords;
using AwesomeAssertions;
using Moq;

namespace xUnitTests.Application.Helpers.PriceToWords;

public class PriceToWordsENTest
{
    private readonly global::Application.Helpers.PriceToWords.PriceToWords _priceToWords;
    private readonly Mock<IMillionsToWords> _millionsToWordsMock;

    public PriceToWordsENTest()
    {
        _millionsToWordsMock = new Mock<IMillionsToWords>(MockBehavior.Strict);

        _priceToWords = new global::Application.Helpers.PriceToWords.PriceToWords(_millionsToWordsMock.Object);
    }

    [Theory]
    [InlineData(1.00, 1, "[MockNumber1] € 0 ct.", Label = "whole euro amount has zero cents")]
    [InlineData(1.99, 1, "[MockNumber1] € 99 ct.", Label = "fraction is written as cents")]
    [InlineData(1.9911111, 1, "[MockNumber1] € 99 ct.", Label = "fraction beyond two digits is truncated to cents")]
    [InlineData(1111111.00, 1111111, "[MockNumber1111111] € 0 ct.", Label = "whole euro part is passed to the number converter unchanged")]
    public void Decode_GivenPrice_ReturnsWords(decimal number, int euros, string expected)
    {
        //Arrange
        _millionsToWordsMock.Setup(x => x.MillionsSplit(euros))
            .Returns($"[MockNumber{euros}]");

        //Act
        string words = _priceToWords.Decode(number);

        //Assert
        words.Should().Be(expected);
        _millionsToWordsMock.Verify(x => x.MillionsSplit(euros), Times.Once());
    }
}
