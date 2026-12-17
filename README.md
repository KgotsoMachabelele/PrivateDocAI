# PrivateDocAI – Phase 1 skeleton

Private document Q&A: ASP.NET Core (.NET 9) + SQL Server + Ollama. React comes in Phase 5.

## Structure

```
src/
  PrivateDocAI.Domain/          Entities (User, Workspace, Document, DocumentChunk, ChatSession, ChatMessage, MessageSource)
  PrivateDocAI.Application/     Interfaces: ILlmClient, IEmbeddingClient, IFileStorage
  PrivateDocAI.Infrastructure/  EF Core AppDbContext, OllamaClient, LocalFileStorage, R2FileStorage (optional)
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

## Ollama spike (no API or database needed)

```powershell
dotnet run --project tools/PrivateDocAI.OllamaSpike            # or pass a base URL, e.g. http://otherhost:11434
```

It calls `/api/chat` (plain and streamed) and `/api/embed` (one input and a batch) through the real `OllamaClient`,
prints the reply and vector size, and exits with code 1 if any check fails.

## Notes

- Embeddings are stored as `varbinary(max)` so this works on any SQL Server Express.
  Similarity search is done in C# in Phase 4 (fine for thousands of chunks).
- Uploaded files go to `src/PrivateDocAI.Api/storage/` by default (`Storage:Provider` = `Local`).
  Set `Storage:Provider` to `R2` to use Cloudflare R2 instead (see below).

## Cloudflare R2 file storage (optional)

Only needed when `Storage:Provider` is `R2`.

1. In the Cloudflare dashboard, open **R2** and create a bucket (default name used here: `privatedocai`).
2. **R2 → Manage API tokens → Create API token** with *Object Read & Write*, scoped to that bucket.
   Copy the Access Key ID and Secret Access Key (the secret is shown once).
3. Store the credentials with user-secrets (never in `appsettings.json`):

```powershell
cd src/PrivateDocAI.Api
dotnet user-secrets set "R2:AccountId"       "<your-account-id>"
dotnet user-secrets set "R2:AccessKeyId"     "<access-key-id>"
dotnet user-secrets set "R2:SecretAccessKey" "<secret-access-key>"
```

In production, use environment variables instead: `R2__AccountId`, `R2__AccessKeyId`, `R2__SecretAccessKey`.
`R2:BucketName` and `R2:KeyPrefix` are in `appsettings.json`. For an EU-jurisdiction bucket set
`R2:ServiceUrl` to `https://<account-id>.eu.r2.cloudflarestorage.com`.

With `Storage:Provider` set to `R2`, the API will not start if any required R2 setting is missing.
