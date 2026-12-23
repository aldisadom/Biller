using AwesomeAssertions;
using BillerContracts.Responses;
using FluentValidation;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Npgsql;
using System.Text.Json;
using WebAPI.Middleware;
using xUnitTests.Helpers;

namespace xUnitTests.WebAPI.Middleware;

public class ErrorCheckingTest
{
    private readonly Mock<ILogger<ErrorChecking>> _loggerMock = new(MockBehavior.Strict);

    private static DefaultHttpContext NewContext() => new()
    {
        RequestServices = new ServiceCollection().BuildServiceProvider(),
        Response = { Body = new MemoryStream() }
    };

    private static ErrorResponse ReadResponse(HttpContext context)
    {
        context.Response.Body.Position = 0;

        return JsonSerializer.Deserialize<ErrorResponse>(context.Response.Body, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
    }

    [Fact]
    public async Task InvokeAsync_GivenValidationException_ReturnsBadRequestAndLogsWarningWithoutStackTrace()
    {
        //Arrange
        DefaultHttpContext context = NewContext();
        ErrorChecking middleware = new(_ => throw new ValidationException("Please use only characters the invoice PDF can show in Name. Can't show: 🔥 (U+1F525)"),
            _loggerMock.Object);

        _loggerMock.SetupLog(LogLevel.Warning);

        //Act
        await middleware.InvokeAsync(context);

        //Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        ReadResponse(context).Should().BeEquivalentTo(new ErrorResponse
        {
            Message = "Validation failure",
            ExtendedMessage = "Please use only characters the invoice PDF can show in Name. Can't show: 🔥 (U+1F525)"
        });

        _loggerMock.VerifyLog(LogLevel.Warning, null, 1);
    }

    [Fact]
    public async Task InvokeAsync_GivenLithuanianMessage_LogsItsLettersAndQuotesUnescaped()
    {
        //Arrange
        DefaultHttpContext context = NewContext();
        ErrorChecking middleware = new(_ => throw new ValidationException("Serija 'ąčę' jau yra"), _loggerMock.Object);

        _loggerMock.SetupLog(LogLevel.Warning);

        //Act
        await middleware.InvokeAsync(context);

        //Assert
        _loggerMock.Verify(l => l.Log(LogLevel.Warning, It.IsAny<EventId>(),
            It.Is<It.IsAnyType>((v, _) => v.ToString()!.Contains("Serija 'ąčę' jau yra")),
            null, It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once());
    }

    [Theory]
    [InlineData(PostgresErrorCodes.UniqueViolation, "duplicate key value violates unique constraint \"uq_series_seller_id_name\"",
        "uq_series_seller_id_name", "Key is already used: series", Label = "unique violation names the table")]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, "insert or update on table \"customers\" violates foreign key constraint \"fk_customers_series_id\"",
        "fk_customers_series_id", "Key does not exist: customers_series_id", Label = "insert with a missing key names the foreign key")]
    [InlineData(PostgresErrorCodes.ForeignKeyViolation, "update or delete on table \"series\" violates foreign key constraint \"fk_customers_series_id\" on table \"customers\"",
        "fk_customers_series_id", "Can not delete (please clear all dependants) or update (item not found): customers_series_id", Label = "delete of a used row names the foreign key")]
    public async Task InvokeAsync_GivenConstraintViolation_ReturnsBadRequestAndLogsWarning(string sqlState, string messageText,
        string constraintName, string expectedMessage)
    {
        //Arrange
        DefaultHttpContext context = NewContext();
        ErrorChecking middleware = new(_ => throw new PostgresException(messageText, "ERROR", "ERROR", sqlState, constraintName: constraintName),
            _loggerMock.Object);

        _loggerMock.SetupLog(LogLevel.Warning);

        //Act
        await middleware.InvokeAsync(context);

        //Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        ReadResponse(context).Should().BeEquivalentTo(new ErrorResponse
        {
            Message = "Validation failure",
            ExtendedMessage = expectedMessage
        });

        _loggerMock.VerifyLog(LogLevel.Warning, null, 1);
    }

    [Fact]
    public async Task InvokeAsync_GivenOtherPostgresError_ReturnsDatabaseErrorAndLogsErrorWithTheException()
    {
        //Arrange
        DefaultHttpContext context = NewContext();
        PostgresException error = new("deadlock detected", "ERROR", "ERROR", PostgresErrorCodes.DeadlockDetected);
        ErrorChecking middleware = new(_ => throw error, _loggerMock.Object);

        _loggerMock.SetupLog(LogLevel.Error, error);

        //Act
        await middleware.InvokeAsync(context);

        //Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        ReadResponse(context).Should().BeEquivalentTo(new ErrorResponse
        {
            Message = "Database error",
            ExtendedMessage = "40P01: deadlock detected"
        });

        _loggerMock.VerifyLog(LogLevel.Error, error, 1);
    }

    [Fact]
    public async Task InvokeAsync_GivenUnknownException_ReturnsGeneralErrorAndLogsErrorWithTheException()
    {
        //Arrange
        DefaultHttpContext context = NewContext();
        InvalidOperationException error = new("The Wall has fallen");
        ErrorChecking middleware = new(_ => throw error, _loggerMock.Object);

        _loggerMock.SetupLog(LogLevel.Error, error);

        //Act
        await middleware.InvokeAsync(context);

        //Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        ReadResponse(context).Should().BeEquivalentTo(new ErrorResponse
        {
            Message = "General error",
            ExtendedMessage = "The Wall has fallen"
        });

        _loggerMock.VerifyLog(LogLevel.Error, error, 1);
    }
}
