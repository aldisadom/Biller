using AwesomeAssertions;
using Validators;

namespace xUnitTests.Validators;

public class EmailValidatorTest
{
    public static IEnumerable<TheoryDataRow<string, bool>> GetEmailTestData()
    {
        yield return new("user@example.com", true) { Label = "plain address is valid" };
        yield return new(" user@example.com ", true) { Label = "address with outer spaces is valid" };
        yield return new("", false) { Label = "empty string is rejected" };
        yield return new("   ", false) { Label = "whitespace is rejected" };
        yield return new("not-an-email", false) { Label = "text without @ is rejected" };
        yield return new("user@example.com.", false) { Label = "trailing dot is rejected" };
        yield return new("User <user@example.com>", false) { Label = "display name form is rejected" };
    }

    [Theory]
    [MemberData(nameof(GetEmailTestData))]
    public void IsValidEmail_GivenEmail_ReturnsExpected(string email, bool expected)
    {
        //Act
        var isValid = EmailValidator.IsValidEmail(email);

        //Assert
        isValid.Should().Be(expected);
    }
}
