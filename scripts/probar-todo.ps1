param(
    [switch]$ConRabbitMq
)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
$testProject = Join-Path $projectRoot 'src\NovaTech.Tests\NovaTech.Tests.csproj'
$spaProject = Join-Path $projectRoot 'clients\novatech-spa'

function Invoke-Checked([string]$description, [scriptblock]$command) {
    Write-Host "`n==> $description"
    & $command
    if ($LASTEXITCODE -ne 0) {
        throw "$description terminó con código $LASTEXITCODE."
    }
}

if ($ConRabbitMq) {
    $runningHosts = @(
        Get-Process NovaTech.Web, NovaTech.Worker -ErrorAction SilentlyContinue
        Get-CimInstance Win32_Process -Filter "Name = 'dotnet.exe'" |
            Where-Object { $_.CommandLine -match 'NovaTech\.(Web|Worker)(\.dll|\.csproj)?' }
    )
    if ($runningHosts) {
        throw 'Detenga NovaTech.Web y NovaTech.Worker antes de las pruebas RabbitMQ: la suite recrea sus colas.'
    }

    Invoke-Checked 'Iniciar y verificar RabbitMQ' {
        docker compose --project-directory $projectRoot up -d --wait
    }
}

Push-Location $projectRoot
try {
    Invoke-Checked 'Pruebas .NET 8' {
        dotnet test $testProject --framework net8.0 --nologo
    }

    # global.json fija el SDK 8 dentro del repositorio; fuera se elige el SDK 10.
    Push-Location ([IO.Path]::GetTempPath())
    try {
        Invoke-Checked 'Pruebas .NET 10' {
            dotnet test $testProject --framework net10.0 --nologo
        }
    } finally {
        Pop-Location
    }

    Invoke-Checked 'SPA: tipos y build' {
        npm run build --prefix $spaProject
    }
    Invoke-Checked 'SPA: pruebas unitarias e integración' {
        npm test --prefix $spaProject
    }
    Invoke-Checked 'SPA: navegador Edge (login y catálogo)' {
        npm run test:e2e --prefix $spaProject
    }

    Write-Host "`nPruebas automatizadas completadas."
} finally {
    Pop-Location
}
