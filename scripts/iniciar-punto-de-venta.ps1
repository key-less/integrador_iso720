$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$spaProject = Join-Path $projectRoot 'clients\novatech-spa'
$certs = Join-Path $spaProject 'certs'
$certificate = Join-Path $certs 'localhost.pem'

if (-not (Get-Command npm.cmd -ErrorAction SilentlyContinue)) {
    throw 'Instala una versión de Node.js compatible con la SPA. El instalador incluye npm.'
}

if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 5173) {
    throw 'Otro proceso usa el puerto 5173. Si es el Punto de venta, abre https://localhost:5173/entrar.'
}

Push-Location $projectRoot
try {
    dotnet dev-certs https --check --trust
    if ($LASTEXITCODE -ne 0) {
        throw 'Ejecuta dotnet dev-certs https --trust, acepta el certificado local y vuelve a intentar.'
    }

    curl.exe --fail --silent --show-error --output NUL --max-time 5 'https://localhost:7180/Account/Login'
    if ($LASTEXITCODE -ne 0) {
        throw 'Inicia NovaTech.Web con el perfil https en Visual Studio y vuelve a ejecutar este script.'
    }

    New-Item -ItemType Directory -Force -Path $certs | Out-Null
    dotnet dev-certs https --export-path $certificate --format Pem --no-password
    if ($LASTEXITCODE -ne 0) {
        throw 'No se pudo exportar el certificado de desarrollo para el Punto de venta.'
    }

    npm.cmd ci --include=dev --prefix $spaProject
    if ($LASTEXITCODE -ne 0) {
        throw "No se pudieron instalar las dependencias del Punto de venta (npm ci: $LASTEXITCODE)."
    }

    Write-Host 'Deja abierta esta consola y abre Punto de venta desde NovaTech cuando Vite indique que ya escucha.'
    npm.cmd run dev --prefix $spaProject
    if ($LASTEXITCODE -ne 0) {
        throw "El servidor del Punto de venta terminó con código $LASTEXITCODE."
    }
} finally {
    Pop-Location
}
