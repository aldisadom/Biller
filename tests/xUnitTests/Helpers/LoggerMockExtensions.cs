using Microsoft.Extensions.Logging;
using Moq;

namespace xUnitTests.Helpers;

public static class LoggerMockExtensions
{
    public static void SetupLog<TLogger>(this Mock<TLogger> loggerMock, LogLevel level, Exception? exception = null)
        where TLogger : class, ILogger
    {
        loggerMock.Setup(l => l.Log(level, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), exception, It.IsAny<Func<It.IsAnyType, Exception?, string>>()));
    }

    public static void VerifyLog<TLogger>(this Mock<TLogger> loggerMock, LogLevel level, Exception? exception, int times)
        where TLogger : class, ILogger
    {
        loggerMock.Verify(l => l.Log(level, It.IsAny<EventId>(), It.IsAny<It.IsAnyType>(), exception, It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Exactly(times));
    }
}
