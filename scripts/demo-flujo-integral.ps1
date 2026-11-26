param(
    [string]$BaseUrl = 'https://localhost:7180'
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$webProject = Join-Path $projectRoot 'src\NovaTech.Web\NovaTech.Web.csproj'
$environmentPath = Join-Path $projectRoot 'docs\api\NovaTech.postman_environment.json'
$collectionPath = Join-Path $projectRoot 'docs\api\NovaTech.postman_collection.json'

$secretLines = & dotnet user-secrets list --project $webProject
if ($LASTEXITCODE -ne 0) { throw 'No se pudieron leer los user-secrets del proyecto Web.' }
$secrets = @{}
foreach ($line in $secretLines) {
    $parts = $line -split ' = ', 2
    if ($parts.Count -eq 2) { $secrets[$parts[0]] = $parts[1] }
}
if ([string]::IsNullOrWhiteSpace($secrets['Seed:AdminPassword'])) {
    throw 'Falta Seed:AdminPassword en user-secrets para autenticar la colección.'
}

$environment = Get-Content -LiteralPath $environmentPath -Raw | ConvertFrom-Json
($environment.values | Where-Object key -eq 'adminPassword').value = $secrets['Seed:AdminPassword']
($environment.values | Where-Object key -eq 'baseUrl').value = $BaseUrl.TrimEnd('/')
$tempEnvironment = Join-Path ([IO.Path]::GetTempPath()) "novatech-postman-$PID.json"
try {
    $json = $environment | ConvertTo-Json -Depth 30
    [IO.File]::WriteAllText($tempEnvironment, $json, [Text.UTF8Encoding]::new($false))
    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    & newman.cmd run $collectionPath -e $tempEnvironment --insecure --reporters=cli
    $ErrorActionPreference = $previousPreference
    if ($LASTEXITCODE -ne 0) { throw "Newman terminó con código $LASTEXITCODE." }
} finally {
    Remove-Item -LiteralPath $tempEnvironment -Force -ErrorAction SilentlyContinue
}
