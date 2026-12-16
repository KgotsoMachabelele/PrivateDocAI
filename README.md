# PrivateDocAI – Phase 1 skeleton

Private document Q&A: ASP.NET Core (.NET 9) + SQL Server + Ollama. React comes in Phase 5.

## Structure

```
src/
  PrivateDocAI.Domain/          Entities (User, Workspace, Document, DocumentChunk, ChatSession, ChatMessage, MessageSource)
  PrivateDocAI.Application/     Interfaces: ILlmClient, IEmbeddingClient, IFileStorage
  PrivateDocAI.Infrastructure/  EF Core AppDbContext, OllamaClient, LocalFileStorage
  PrivateDocAI.Api/             Program.cs, HealthController, appsettings.json
```

## Before you start

- .NET 9 SDK: `dotnet --version` should show 9.x
- SQL Server Express running (default instance name `SQLEXPRESS`)
- Ollama running, with `llama3.2:3b` and `nomic-embed-text` pulled

If your SQL Server isn't `localhost\SQLEXPRESS`, change `ConnectionStrings:Default`
in `src/PrivateDocAI.Api/appsettings.json` (e.g. `Server=localhost;` or `Server=(localdb)\\MSSQLLocalDB;`).

## Setup

```powershell
cd PrivateDocAI
Set-ExecutionPolicy -Scope Process Bypass
.\setup.ps1
dotnet run --project src/PrivateDocAI.Api
```

Swagger opens at http://localhost:5080/swagger.

## Test it (Phase 1 + 2 done when all three work)

| Endpoint | Expect |
|---|---|
| `GET /api/health/db` | `{"database":"connected"}` |
| `GET /api/health/embed` | `"dimensions": 768` |
| `GET /api/health/chat` | a short answer from llama3.2:3b |

## Notes

- Embeddings are stored as `varbinary(max)` so this works on any SQL Server Express.
  Similarity search is done in C# in Phase 4 (fine for thousands of chunks).
- Uploaded files go to `src/PrivateDocAI.Api/storage/`. Add `storage/` to `.gitignore`.
