using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using PrivateDocAI.Application;

namespace PrivateDocAI.Infrastructure.Ollama;

public class OllamaOptions
{
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string ChatModel { get; set; } = "llama3.2:3b";
    public string EmbeddingModel { get; set; } = "nomic-embed-text";
    public int ContextLength { get; set; } = 4096;
    public double Temperature { get; set; } = 0.2;
    public int TimeoutSeconds { get; set; } = 300;
}

/// <summary>Calls the local Ollama server for chat and embeddings.</summary>
public class OllamaClient(HttpClient http, IOptions<OllamaOptions> options) : ILlmClient, IEmbeddingClient
{
    private readonly OllamaOptions _opt = options.Value;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<string> ChatAsync(IReadOnlyList<LlmMessage> messages, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("/api/chat", BuildChatRequest(messages, stream: false), Json, ct);
        await EnsureSuccess(response, ct);
        var body = await response.Content.ReadFromJsonAsync<ChatResponse>(Json, ct);
        return body?.Message?.Content ?? string.Empty;
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        IReadOnlyList<LlmMessage> messages,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/chat")
        {
            Content = JsonContent.Create(BuildChatRequest(messages, stream: true), options: Json)
        };
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        await EnsureSuccess(response, ct);

        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        // Ollama streams one JSON object per line (NDJSON).
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var chunk = JsonSerializer.Deserialize<ChatResponse>(line, Json);
            if (!string.IsNullOrEmpty(chunk?.Message?.Content))
                yield return chunk.Message.Content;
            if (chunk?.Done == true) yield break;
        }
    }

    public async Task<float[]> EmbedAsync(string text, CancellationToken ct = default)
        => (await EmbedManyAsync([text], ct))[0];

    public async Task<IReadOnlyList<float[]>> EmbedManyAsync(IReadOnlyList<string> texts, CancellationToken ct = default)
    {
        var response = await http.PostAsJsonAsync("/api/embed",
            new EmbedRequest(_opt.EmbeddingModel, texts), Json, ct);
        await EnsureSuccess(response, ct);
        var body = await response.Content.ReadFromJsonAsync<EmbedResponse>(Json, ct);
        return body?.Embeddings ?? [];
    }

    private ChatRequest BuildChatRequest(IReadOnlyList<LlmMessage> messages, bool stream) =>
        new(_opt.ChatModel,
            messages.Select(m => new ChatMsg(m.Role, m.Content)).ToList(),
            stream,
            new ChatOptions(_opt.ContextLength, _opt.Temperature));

    private static async Task EnsureSuccess(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;
        var error = await response.Content.ReadAsStringAsync(ct);
        throw new HttpRequestException($"Ollama returned {(int)response.StatusCode}: {error}");
    }

    // ---- Ollama wire format ----
    private record ChatMsg(string Role, string Content);
    private record ChatOptions(
        [property: JsonPropertyName("num_ctx")] int NumCtx,
        [property: JsonPropertyName("temperature")] double Temperature);
    private record ChatRequest(string Model, List<ChatMsg> Messages, bool Stream, ChatOptions Options);
    private record ChatResponse(ChatMsg? Message, bool Done);
    private record EmbedRequest(string Model, IReadOnlyList<string> Input);
    private record EmbedResponse(List<float[]> Embeddings);
}
