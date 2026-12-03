using System;

namespace ICG.NetCore.Utilities.Email.Testing;

/// <summary>
///     Thrown when an email outbox assertion fails. Test framework neutral: xUnit, NUnit and MSTest all report it as a
///     failure.
/// </summary>
public class EmailAssertionException : Exception
{
    /// <summary>
    ///     Creates a new assertion exception
    /// </summary>
    public EmailAssertionException(string message) : base(message)
    {
    }
}
