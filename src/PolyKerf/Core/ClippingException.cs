using System;

namespace PolyKerf;

/// <summary>An operation failed inside the engine, so there is no result. Unusable input throws an
/// <see cref="ArgumentException"/> instead.</summary>
public class ClippingException : InvalidOperationException
{
    /// <summary>Creates the exception with a general message.</summary>
    public ClippingException() : base("The polygon operation failed.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public ClippingException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception with a message and a cause.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The exception that caused this one.</param>
    public ClippingException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
