namespace EInvoice.Core;

/// <summary>A problem with the AI service whose message can be shown to the user as is.</summary>
public class AssistantException(string message, Exception? inner = null) : Exception(message, inner);
