namespace PayLink.Tests;

public class UnitTest1
{
    [Fact]
    public void Application_Should_Return_True()
    {
        // Arrange
        bool applicationIsReady = true;

        // Act
        bool result = applicationIsReady;

        // Assert
        Assert.True(result);
    }
}
