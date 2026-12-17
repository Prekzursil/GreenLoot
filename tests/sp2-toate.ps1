# GreenLoot - toate testele automate pentru Sprint 2
# Rulare, din folderul GreenLoot, cu Docker Desktop si API-ul pornite din Visual Studio:
#   powershell -ExecutionPolicy Bypass -File tests\sp2-toate.ps1
# Optional: -FaraReset  (nu reseteaza baza de date; unele teste pot da FAIL pe date deja folosite)
#
# Scripturile lui Cezar modifica datele demo in moduri incompatibile (unul aproba actiunea PROPUSA,
# altul o respinge), asa ca baza de date se reseteaza de doua ori. La fiecare reset scriptul
# iti cere sa repornesti API-ul din Visual Studio (Stop, apoi Run): la pornire API-ul aplica
# migratiile si pune datele demo.

param([switch]$FaraReset)

$teste = $PSScriptRoot
# TLS: fiecare script .mjs accepta certificatul de dezvoltare doar pentru localhost;
# mai jos se face la fel, numai pentru apelul catre 127.0.0.1.

# fiecare grup ruleaza pe o baza de date proaspata
$grupuri = @(
  @('api-smoke.mjs', 'sp2-progres.mjs', 'sp2-moderare.mjs'),
  @('sp2-panou-coordonator.mjs', 'sp2-flux.mjs'),
  @('admin-conturi.mjs'),
  @('admin-moderare.mjs')
)

function Get-ContainerDb {
  docker ps --format '{{.Names}}|{{.Ports}}' |
    Where-Object { $_ -match ':3307->3306' } |
    ForEach-Object { ($_ -split '\|')[0] } |
    Select-Object -First 1
}

function Test-Api {
  node -e "process.env.NODE_TLS_REJECT_UNAUTHORIZED='0'; fetch('https://127.0.0.1:7080/api/regiuni').then(r => r.json()).then(j => process.exit(Array.isArray(j) && j.length > 0 ? 0 : 1)).catch(() => process.exit(1))" 2>$null
  return ($LASTEXITCODE -eq 0)
}

function Wait-Api {
  Write-Host 'Astept API-ul (migratii + date demo)...' -NoNewline
  for ($i = 0; $i -lt 90; $i++) {
    if (Test-Api) { Write-Host ' gata.'; Start-Sleep -Seconds 3; return $true }
    Write-Host '.' -NoNewline
    Start-Sleep -Seconds 2
  }
  Write-Host ' API-ul nu raspunde dupa 3 minute.' -ForegroundColor Red
  return $false
}

function Reset-Baza {
  $c = Get-ContainerDb
  if (-not $c) { throw 'Nu gasesc containerul MySQL pe portul 3307. Porneste Docker si API-ul din Visual Studio.' }
  Write-Host "`nResetez baza de date (container $c)..." -ForegroundColor Cyan
  # parola nu apare pe linia de comandă a docker: -e MYSQL_PWD (fără valoare) o ia din mediul
  # procesului și o dă containerului; variabila se șterge după reset
  $parolaVeche = $env:MYSQL_PWD
  $env:MYSQL_PWD = if ($env:PAROLA_BD) { $env:PAROLA_BD } else { 'greenloot_dev' }
  docker exec -i -e MYSQL_PWD $c mysql -ugreenloot -e "DROP DATABASE IF EXISTS greenloot; CREATE DATABASE greenloot CHARACTER SET utf8mb4;" 2>$null
  $env:MYSQL_PWD = $parolaVeche
  if ($LASTEXITCODE -ne 0) { throw 'Resetarea bazei de date a esuat.' }
  Write-Host 'Baza de date e goala. Reporneste ACUM API-ul din Visual Studio (Stop, apoi Run),' -ForegroundColor Yellow
  Read-Host 'apoi apasa Enter aici'
  if (-not (Wait-Api)) { throw 'API-ul nu a pornit.' }
}

# parola conturilor demo nu are o valoare prestabilita (Demo:Parola): se da prin mediul procesului
if (-not $env:PAROLA_DEMO) {
  Write-Host 'Lipseste PAROLA_DEMO (parola conturilor demo = Demo:Parola). Seteaz-o inainte:  $env:PAROLA_DEMO="..."' -ForegroundColor Red
  exit 1
}

if (-not (Test-Api)) {
  Write-Host 'API-ul nu raspunde pe https://127.0.0.1:7080. Porneste-l din Visual Studio si ruleaza din nou.' -ForegroundColor Red
  exit 1
}

$rezultate = @()
Push-Location $teste
try {
  foreach ($grup in $grupuri) {
    if (-not $FaraReset) { Reset-Baza }
    foreach ($t in $grup) {
      if (-not (Test-Path $t)) {
        $rezultate += [pscustomobject]@{ Test = $t; Rezultat = 'LIPSESTE'; FAIL = '-' }
        continue
      }
      Write-Host "`n==================== $t ====================" -ForegroundColor Cyan
      $iesire = & node $t 2>&1
      $cod = $LASTEXITCODE
      $iesire | ForEach-Object { Write-Host $_ }
      $nrFail = @($iesire | Select-String -Pattern '\bFAIL\b' | Where-Object { $_ -notmatch '\d+ FAIL' }).Count
      $stare = if ($cod -eq 0 -and $nrFail -eq 0) { 'OK' } else { 'ESUAT' }
      $rezultate += [pscustomobject]@{ Test = $t; Rezultat = $stare; FAIL = $nrFail }
    }
  }
}
finally {
  Pop-Location
}

Write-Host "`n==================== Rezumat ====================" -ForegroundColor Cyan
$rezultate | Format-Table -AutoSize | Out-String | Write-Host
if ($rezultate | Where-Object { $_.Rezultat -ne 'OK' }) { exit 1 } else { Write-Host 'Toate testele au trecut.' -ForegroundColor Green }
