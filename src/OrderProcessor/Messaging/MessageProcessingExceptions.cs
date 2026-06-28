namespace OrderProcessor.Messaging;

/// <summary>The message body could not be parsed into an order. Replaying will not help, so dead-letter it.</summary>
public sealed class UnreadableMessageException : Exception
{
    public UnreadableMessageException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}

/// <summary>A transient downstream failure (storage or Event Grid). Abandon so Service Bus redelivers.</summary>
public sealed class TransientProcessingException : Exception
{
    public TransientProcessingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
