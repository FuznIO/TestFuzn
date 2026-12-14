namespace Fuzn.TestFuzn;

/// <summary>
/// The exception that fails a load test when one or more of its asserts fail. The message lists every failed assert.
/// </summary>
public class LoadAssertException : Exception
{
    /// <summary>
    /// Creates the exception.
    /// </summary>
    /// <param name="message">The text that lists the failed asserts.</param>
    public LoadAssertException(string message) : base(message)
    {
    }
}
