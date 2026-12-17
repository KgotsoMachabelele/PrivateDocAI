// Ollama spike: proves C# can get a chat reply (/api/chat) and an embedding (/api/embed)
// from the local Ollama server, using the same OllamaClient the API uses.
//
//   dotnet run --project tools/PrivateDocAI.OllamaSpike [baseUrl]
//
// Exit code 0 = all checks passed, 1 = something failed.

using System.Diagnostics;
using Microsoft.Extensions.Options;
using PrivateDocAI.Application;
using PrivateDocAI.Infrastructure.Ollama;

var options = new OllamaOptions();
if (args.Length > 0) options.BaseUrl = args[0];

using var http = new HttpClient
{
    BaseAddress = new Uri(options.BaseUrl),
    Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds)
};
var client = new OllamaClient(http, Options.Create(options));

Console.WriteLine($"Ollama: {options.BaseUrl}  chat={options.ChatModel}  embed={options.EmbeddingModel}");
Console.WriteLine();

var failures = 0;

// 1. Chat, non-streaming
await Check("chat (/api/chat, stream=false)", async () =>
{
    var reply = await client.ChatAsync(
    [
        new LlmMessage("system", "You are a concise assistant. Answer in one sentence."),
        new LlmMessage("user", "What is the capital of South Africa's legislature?")
    ]);
    if (string.IsNullOrWhiteSpace(reply)) throw new Exception("empty reply");
    return $"reply: {reply.Trim()}";
});

// 2. Chat, streaming (NDJSON)
await Check("chat (/api/chat, stream=true)", async () =>
{
    var chunks = 0;
    Console.Write("    ");
    await foreach (var token in client.StreamChatAsync([new LlmMessage("user", "Count from 1 to 5, comma separated.")]))
    {
        Console.Write(token);
        chunks++;
    }
    Console.WriteLine();
    if (chunks == 0) throw new Exception("no chunks streamed");
    return $"{chunks} chunks";
});

// 3. Embeddings, single and batch
float[] cat = [], kitten = [], invoice = [];
await Check("embed (/api/embed, one input)", async () =>
{
    cat = await client.EmbedAsync("The cat sat on the mat.");
    if (cat.Length == 0) throw new Exception("empty vector");
    return $"dimensions: {cat.Length}, first values: [{string.Join(", ", cat.Take(4).Select(v => v.ToString("F4")))} ...]";
});

await Check("embed (/api/embed, batch of 2)", async () =>
{
    var batch = await client.EmbedManyAsync(["A kitten rested on the rug.", "Invoice total due within 30 days."]);
    if (batch.Count != 2) throw new Exception($"expected 2 vectors, got {batch.Count}");
    (kitten, invoice) = (batch[0], batch[1]);
    var related = Cosine(cat, kitten);
    var unrelated = Cosine(cat, invoice);
    if (related <= unrelated) throw new Exception($"similar text scored lower ({related:F3}) than unrelated ({unrelated:F3})");
    return $"cosine(cat, kitten) = {related:F3}  >  cosine(cat, invoice) = {unrelated:F3}";
});

Console.WriteLine();
Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : $"{failures} CHECK(S) FAILED");
return failures == 0 ? 0 : 1;

async Task Check(string name, Func<Task<string>> run)
{
    Console.WriteLine($"[..] {name}");
    var sw = Stopwatch.StartNew();
    try
    {
        var detail = await run();
        Console.WriteLine($"[OK] {name}  ({sw.ElapsedMilliseconds} ms)");
        Console.WriteLine($"    {detail}");
    }
    catch (Exception ex)
    {
        failures++;
        Console.WriteLine($"[FAIL] {name}  ({sw.ElapsedMilliseconds} ms)");
        Console.WriteLine($"    {ex.GetType().Name}: {ex.Message}");
    }
}

static double Cosine(float[] a, float[] b)
{
    double dot = 0, na = 0, nb = 0;
    for (var i = 0; i < a.Length; i++) { dot += a[i] * b[i]; na += a[i] * a[i]; nb += b[i] * b[i]; }
    return dot / (Math.Sqrt(na) * Math.Sqrt(nb));
}
