namespace PrivateDocAI.Application;

/// <summary>One turn in a conversation sent to the LLM. Role: "system", "user" or "assistant".</summary>
public record LlmMessage(string Role, string Content);

/// <summary>Talks to the chat model (Ollama today, vLLM or anything else later).</summary>
public interface ILlmClient
{
    Task<string> ChatAsync(IReadOnlyList<LlmMessage> messages, CancellationToken ct = default);

    IAsyncEnumerable<string> StreamChatAsync(IReadOnlyList<LlmMessage> messages, CancellationToken ct = default);
}

/// <summary>Turns text into embedding vectors for search.</summary>
public interface IEmbeddingClient
{
    Task<float[]> EmbedAsync(string text, CancellationToken ct = default);

    Task<IReadOnlyList<float[]>> EmbedManyAsync(IReadOnlyList<string> texts, CancellationToken ct = default);
}

/// <summary>Saves and loads the original uploaded files.</summary>
public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string fileName, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storagePath, CancellationToken ct = default);
    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}
