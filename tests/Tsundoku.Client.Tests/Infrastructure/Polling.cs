namespace Tsundoku.Client.Tests.Infrastructure;

/// <summary>
/// Waits for work the code under test does in the background
/// </summary>
public static class Polling
{
    #region Methods

    /// <summary>
    /// Waits until a condition is met and fails after a few seconds
    /// </summary>
    /// <param name="condition">Condition</param>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public static async Task UntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (condition() == false)
        {
            Assert.True(DateTime.UtcNow < deadline, "The condition was not met in time.");

            await Task.Delay(5, Xunit.TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Gives work that must not happen the time to happen
    /// </summary>
    /// <returns>A <see cref="Task"/> representing the asynchronous operation</returns>
    public static Task SettleAsync()
    {
        return Task.Delay(50, Xunit.TestContext.Current.CancellationToken);
    }

    #endregion // Methods
}