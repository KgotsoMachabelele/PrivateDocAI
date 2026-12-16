# Run from the PrivateDocAI folder in PowerShell:  .\setup.ps1
# If scripts are blocked, first run:  Set-ExecutionPolicy -Scope Process Bypass

$ErrorActionPreference = "Stop"
function Check($step) { if ($LASTEXITCODE -ne 0) { Write-Host "FAILED at: $step" -ForegroundColor Red; exit 1 } }

Write-Host "1/6 Creating solution..." -ForegroundColor Cyan
Remove-Item PrivateDocAI.sln, PrivateDocAI.slnx -ErrorAction SilentlyContinue
dotnet new sln -n PrivateDocAI --format sln; Check "new sln"
dotnet sln PrivateDocAI.sln add `
  src/PrivateDocAI.Domain/PrivateDocAI.Domain.csproj `
  src/PrivateDocAI.Application/PrivateDocAI.Application.csproj `
  src/PrivateDocAI.Infrastructure/PrivateDocAI.Infrastructure.csproj `
  src/PrivateDocAI.Api/PrivateDocAI.Api.csproj; Check "sln add"

Write-Host "2/6 Installing EF Core tools (v9, to match the project)..." -ForegroundColor Cyan
dotnet tool uninstall --global dotnet-ef 2>$null
dotnet tool install --global dotnet-ef --version "9.*"; Check "dotnet-ef"

Write-Host "3/6 Restoring packages..." -ForegroundColor Cyan
dotnet restore PrivateDocAI.sln; Check "restore"

Write-Host "4/6 Building..." -ForegroundColor Cyan
dotnet build PrivateDocAI.sln --no-restore; Check "build"

Write-Host "5/6 Creating first migration..." -ForegroundColor Cyan
if (-not (Test-Path "src/PrivateDocAI.Infrastructure/Persistence/Migrations")) {
  dotnet ef migrations add InitialCreate `
    --project src/PrivateDocAI.Infrastructure `
    --startup-project src/PrivateDocAI.Api `
    --output-dir Persistence/Migrations; Check "migration"
}

Write-Host "6/6 Creating database in SQL Server..." -ForegroundColor Cyan
dotnet ef database update `
  --project src/PrivateDocAI.Infrastructure `
  --startup-project src/PrivateDocAI.Api; Check "database update"

Write-Host "Done. Start the API with:  dotnet run --project src/PrivateDocAI.Api" -ForegroundColor Green
