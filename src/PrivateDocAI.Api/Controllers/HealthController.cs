using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PrivateDocAI.Application;
using PrivateDocAI.Infrastructure.Persistence;

namespace PrivateDocAI.Api.Controllers;

/// <summary>Checks that SQL Server and Ollama are reachable. Also the Phase 2 "spike" test.</summary>
[ApiController]
[Route("api/health")]
public class HealthController(AppDbContext db, ILlmClient llm, IEmbeddingClient embedder) : ControllerBase
{
    [HttpGet("db")]
    public async Task<IActionResult> Database(CancellationToken ct)
    {
        var ok = await db.Database.CanConnectAsync(ct);
        return ok ? Ok(new { database = "connected" })
                  : StatusCode(503, new { database = "cannot connect" });
    }

    [HttpGet("chat")]
    public async Task<IActionResult> Chat([FromQuery] string prompt = "Say hello in one short sentence.", CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var answer = await llm.ChatAsync([new LlmMessage("user", prompt)], ct);
        return Ok(new { prompt, answer, seconds = Math.Round(sw.Elapsed.TotalSeconds, 1) });
    }

    [HttpGet("embed")]
    public async Task<IActionResult> Embed([FromQuery] string text = "hello world", CancellationToken ct = default)
    {
        var vector = await embedder.EmbedAsync(text, ct);
        return Ok(new { text, dimensions = vector.Length, first5 = vector.Take(5) });
    }
}
