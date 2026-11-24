# GreenLoot - schelet Angular + ASP.NET Core Web API (Clean Architecture)
# Se pune in radacina repo-ului (C:\Users\alexi\source\repos\GreenLoot) si se ruleaza cu:
#   powershell -ExecutionPolicy Bypass -File .\setup-angular-api.ps1

$ErrorActionPreference = "Stop"
$Root = $PSScriptRoot
Set-Location $Root

function Run {
    param([string]$Cmd, [string[]]$CmdArgs)
    Write-Host ">> $Cmd $($CmdArgs -join ' ')" -ForegroundColor Cyan
    & $Cmd @CmdArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host "EROARE la: $Cmd $($CmdArgs -join ' ')" -ForegroundColor Red
        exit 1
    }
}

function Step([string]$Text) {
    Write-Host ""
    Write-Host "=== $Text ===" -ForegroundColor Yellow
}

# ---------- 0. Verificari ----------
Step "0. Verific instrumentele"

if (-not (Test-Path (Join-Path $Root ".git"))) {
    Write-Host "Scriptul trebuie pus in radacina repo-ului (unde e folderul .git)." -ForegroundColor Red
    exit 1
}

foreach ($tool in @("git", "dotnet", "node", "npx.cmd")) {
    if (-not (Get-Command $tool -ErrorAction SilentlyContinue)) {
        Write-Host "Lipseste: $tool. Instaleaza-l si ruleaza din nou scriptul." -ForegroundColor Red
        if ($tool -in @("node", "npx.cmd")) { Write-Host "Node.js LTS: https://nodejs.org" }
        exit 1
    }
}

$sdks = & dotnet --list-sdks
if (-not ($sdks -match "^10\.")) {
    Write-Host "Nu gasesc .NET SDK 10. Instaleaza-l (sau actualizeaza Visual Studio)." -ForegroundColor Red
    exit 1
}
Write-Host "node $(node -v), dotnet SDK 10 gasit." -ForegroundColor Green

if ((Test-Path (Join-Path $Root "server")) -or (Test-Path (Join-Path $Root "client"))) {
    Write-Host "Exista deja folderul server/ sau client/. Opresc, ca sa nu suprascriu nimic." -ForegroundColor Red
    exit 1
}

# ---------- 1. Branch nou si curatenie ----------
Step "1. Branch nou si stergerea proiectului Razor Pages"

Run "git" @("checkout", "-b", "feature/schelet-angular-api")

$oldProject = Join-Path $Root "GreenLoot"
if (Test-Path $oldProject) {
    Remove-Item -Recurse -Force $oldProject
    Write-Host "Sters: GreenLoot/ (proiectul Razor Pages)"
}
foreach ($f in @("GreenLoot.slnx", "GreenLoot.sln")) {
    $p = Join-Path $Root $f
    if (Test-Path $p) { Remove-Item -Force $p; Write-Host "Sters: $f" }
}
$vs = Join-Path $Root ".vs"
if (Test-Path $vs) { Remove-Item -Recurse -Force $vs -ErrorAction SilentlyContinue }

# ---------- 2. Server: 4 proiecte (Clean Architecture) ----------
Step "2. Server ASP.NET Core (Api, Application, Domain, Infrastructure)"

New-Item -ItemType Directory -Path (Join-Path $Root "server") | Out-Null
Set-Location (Join-Path $Root "server")

Run "dotnet" @("new", "sln", "-n", "GreenLoot")
Run "dotnet" @("new", "webapi", "-n", "GreenLoot.Api", "--use-controllers", "-f", "net10.0")
Run "dotnet" @("new", "classlib", "-n", "GreenLoot.Domain", "-f", "net10.0")
Run "dotnet" @("new", "classlib", "-n", "GreenLoot.Application", "-f", "net10.0")
Run "dotnet" @("new", "classlib", "-n", "GreenLoot.Infrastructure", "-f", "net10.0")

# sterge Class1.cs generat automat in bibliotecile goale
foreach ($lib in @("GreenLoot.Domain", "GreenLoot.Application", "GreenLoot.Infrastructure")) {
    $c = Join-Path $lib "Class1.cs"
    if (Test-Path $c) { Remove-Item $c }
}

$slnFile = (Get-ChildItem -Filter "GreenLoot.sln*" | Select-Object -First 1).Name
Run "dotnet" @("sln", $slnFile, "add",
    "GreenLoot.Api/GreenLoot.Api.csproj",
    "GreenLoot.Domain/GreenLoot.Domain.csproj",
    "GreenLoot.Application/GreenLoot.Application.csproj",
    "GreenLoot.Infrastructure/GreenLoot.Infrastructure.csproj")

# dependentele sunt orientate spre Domain
Run "dotnet" @("add", "GreenLoot.Application/GreenLoot.Application.csproj", "reference",
    "GreenLoot.Domain/GreenLoot.Domain.csproj")
Run "dotnet" @("add", "GreenLoot.Infrastructure/GreenLoot.Infrastructure.csproj", "reference",
    "GreenLoot.Application/GreenLoot.Application.csproj",
    "GreenLoot.Domain/GreenLoot.Domain.csproj")
Run "dotnet" @("add", "GreenLoot.Api/GreenLoot.Api.csproj", "reference",
    "GreenLoot.Application/GreenLoot.Application.csproj",
    "GreenLoot.Infrastructure/GreenLoot.Infrastructure.csproj")

Run "dotnet" @("build")

# ---------- 3. Client Angular ----------
Step "3. Client Angular (poate dura cateva minute)"

Set-Location $Root
Run "npx.cmd" @("-y", "@angular/cli@latest", "new", "client",
    "--routing", "--style=scss", "--skip-git", "--ssr=false", "--interactive=false")

Set-Location (Join-Path $Root "client")
Run "npx.cmd" @("ng", "add", "@angular/material", "--skip-confirmation", "--interactive=false")
Run "npx.cmd" @("ng", "build")

# ---------- Gata ----------
Set-Location $Root
Step "Gata"
Write-Host "Structura:" -ForegroundColor Green
Write-Host "  client/   -> Angular (ng serve din folderul client)"
Write-Host "  server/   -> $slnFile cu GreenLoot.Api, .Application, .Domain, .Infrastructure"
Write-Host ""
Write-Host "Urmatorii pasi:"
Write-Host "  git status        (verifica sa nu apara node_modules, bin, obj)"
Write-Host "  git add ."
Write-Host "  git commit -m `"Schelet Angular + Web API (Clean Architecture)`""
Write-Host "  git push -u origin feature/schelet-angular-api"
