using Application.Helpers.NumberToWords;

namespace Application.Helpers.PriceToWords;

public class PriceToWords : IPriceToWords
{
    private readonly IMillionsToWords _millionsToWords;

    public PriceToWords(IMillionsToWords millionsToWords)
    {
        _millionsToWords = millionsToWords;
    }

    public string Decode(decimal price)
    {
        string euros = _millionsToWords.MillionsSplit((int)price);
        string cents = ((int)(price * 100 % 100)).ToString();
        return $"{euros} € {cents} ct.";
    }
}
