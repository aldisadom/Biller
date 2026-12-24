using AwesomeAssertions;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Routing;
using WebAPI.Middleware;

namespace xUnitTests.WebAPI.Middleware;

public class ModelStateErrorsTest
{
    [Fact]
    public void ThrowValidationException_GivenOneError_ThrowsItsMessage()
    {
        //Arrange
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("PageSize", "The value '7' is invalid.");

        //Act
        Action act = () => ModelStateErrors.ThrowValidationException(CreateContext(modelState));

        //Assert
        act.Should().Throw<ValidationException>()
            .Which.Message.Should().Be("The value '7' is invalid.");
    }

    [Fact]
    public void ThrowValidationException_GivenSeveralErrors_ThrowsOnePerLine()
    {
        //Arrange
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Page", "The value 'abc' is not valid for Page.");
        modelState.AddModelError("PageSize", "The value '7' is invalid.");

        //Act
        Action act = () => ModelStateErrors.ThrowValidationException(CreateContext(modelState));

        //Assert
        act.Should().Throw<ValidationException>()
            .Which.Message.Should().Be($"The value 'abc' is not valid for Page.{Environment.NewLine}The value '7' is invalid.");
    }

    [Fact]
    public void ThrowValidationException_GivenErrorWithOnlyException_HidesExceptionText()
    {
        //Arrange
        var modelState = new ModelStateDictionary();
        modelState.AddModelError("Body", new InvalidOperationException("Converter failed at Biller.Internal"), new EmptyModelMetadataProvider().GetMetadataForType(typeof(string)));

        //Act
        Action act = () => ModelStateErrors.ThrowValidationException(CreateContext(modelState));

        //Assert
        act.Should().Throw<ValidationException>()
            .Which.Message.Should().Be("The input was not valid.");
    }

    private static ActionContext CreateContext(ModelStateDictionary modelState)
    {
        return new(new DefaultHttpContext(), new RouteData(), new ActionDescriptor(), modelState);
    }
}
