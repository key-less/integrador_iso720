#Requires -Version 5.1
<#
.SYNOPSIS
    Prepara el entorno local de NovaTech: credenciales del administrador semilla (user-secrets),
    instancia LocalDB y migraciones.

.DESCRIPTION
    Las credenciales nunca se escriben en archivos del repositorio. Se guardan en el almacén
    de user-secrets del usuario actual (%APPDATA%\Microsoft\UserSecrets\<UserSecretsId>) y se
    envían por stdin, por lo que no quedan en la línea de comandos ni en el historial.

.PARAMETER AdminEmail
    Email del administrador semilla. Por defecto: admin@novatech.com

.PARAMETER GenerarPassword
    Genera una contraseña aleatoria que cumple la política y la muestra una sola vez.
    Sin este switch, la contraseña se solicita de forma oculta.

.PARAMETER Framework
    Target framework para las migraciones y el mensaje final. net8.0 (por defecto, abre en
    Visual Studio 2022) o net10.0 (Visual Studio 2026).

.PARAMETER DatosDemo
    Activa los datos de demostración (usuarios por rol, historial de ventas, cobros y alertas de
    existencia). Los usuarios de demostración usan la misma contraseña que el administrador.
    Solo se siembran en una base sin ventas.

.PARAMETER OmitirBaseDatos
    No inicia LocalDB ni aplica migraciones; solo configura las credenciales.

.EXAMPLE
    ./scripts/setup-dev.ps1
.EXAMPLE
    ./scripts/setup-dev.ps1 -GenerarPassword
.EXAMPLE
    ./scripts/setup-dev.ps1 -DatosDemo
#>
[CmdletBinding()]
param(
    [string]$AdminEmail = 'admin@novatech.com',
    [ValidateSet('net8.0', 'net10.0')]
    [string]$Framework = 'net8.0',
    [switch]$GenerarPassword,
    [switch]$DatosDemo,
    [switch]$OmitirBaseDatos
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
$proyectoWeb = Join-Path $raiz 'src/NovaTech.Web'
$proyectoInfra = Join-Path $raiz 'src/NovaTech.Infrastructure'
$instancia = 'MSSQLLocalDB'

function Test-PoliticaPassword([string]$password) {
    $password.Length -ge 8 -and
    $password -cmatch '\p{Lu}' -and
    $password -cmatch '\p{Ll}' -and
    $password -match '\d' -and
    $password -match '[^\p{L}\d\s]'
}

function New-PasswordAleatoria {
    $grupos = @(
        'ABCDEFGHJKLMNPQRSTUVWXYZ',
        'abcdefghijkmnopqrstuvwxyz',
        '23456789',
        '!@#$%*-_+=?'
    )
    $todos = -join $grupos
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try {
        $indice = {
            param([int]$max)
            $bytes = [byte[]]::new(4)
            $rng.GetBytes($bytes)
            [int]([BitConverter]::ToUInt32($bytes, 0) % [uint32]$max)
        }
        $caracteres = [System.Collections.Generic.List[char]]::new()
        foreach ($g in $grupos) { $caracteres.Add($g[(& $indice $g.Length)]) }
        while ($caracteres.Count -lt 20) { $caracteres.Add($todos[(& $indice $todos.Length)]) }
        for ($i = $caracteres.Count - 1; $i -gt 0; $i--) {
            $j = & $indice ($i + 1)
            $tmp = $caracteres[$i]; $caracteres[$i] = $caracteres[$j]; $caracteres[$j] = $tmp
        }
        -join $caracteres
    }
    finally { $rng.Dispose() }
}

function Read-PasswordOculta {
    while ($true) {
        $s1 = Read-Host 'Contraseña del administrador' -AsSecureString
        $s2 = Read-Host 'Confirmar contraseña' -AsSecureString
        $p1 = [System.Net.NetworkCredential]::new('', $s1).Password
        $p2 = [System.Net.NetworkCredential]::new('', $s2).Password
        if ($p1 -cne $p2) { Write-Warning 'Las contraseñas no coinciden.'; continue }
        if (-not (Test-PoliticaPassword $p1)) {
            Write-Warning 'Mínimo 8 caracteres con mayúsculas, minúsculas, números y caracteres especiales.'
            continue
        }
        return $p1
    }
}

function Set-UserSecretsPorStdin([string]$Proyecto, [hashtable]$Valores) {
    $inicio = [System.Diagnostics.ProcessStartInfo]::new('dotnet', "user-secrets set --project `"$Proyecto`"")
    $inicio.UseShellExecute = $false
    $inicio.RedirectStandardInput = $true
    $inicio.RedirectStandardOutput = $true
    $inicio.RedirectStandardError = $true
    $codificacionOriginal = [Console]::InputEncoding
    [Console]::InputEncoding = [System.Text.UTF8Encoding]::new($false)
    try { $proceso = [System.Diagnostics.Process]::Start($inicio) }
    finally { [Console]::InputEncoding = $codificacionOriginal }
    $proceso.StandardInput.Write(($Valores | ConvertTo-Json -Compress))
    $proceso.StandardInput.Close()
    $errores = $proceso.StandardError.ReadToEnd()
    $proceso.WaitForExit()
    if ($proceso.ExitCode -ne 0) { throw "No se pudieron guardar los user-secrets: $errores" }
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'No se encontró el SDK de .NET (dotnet).' }

$AdminEmail = $AdminEmail.Trim().ToLowerInvariant()
if ($AdminEmail -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$') { throw "Email inválido: $AdminEmail" }

$password = if ($GenerarPassword) { New-PasswordAleatoria } else { Read-PasswordOculta }

Set-UserSecretsPorStdin -Proyecto $proyectoWeb -Valores @{ 'Seed:AdminEmail' = $AdminEmail; 'Seed:AdminPassword' = $password }
Write-Host "Credenciales guardadas en user-secrets para $AdminEmail." -ForegroundColor Green

if ($DatosDemo) {
    Set-UserSecretsPorStdin -Proyecto $proyectoWeb -Valores @{ 'DatosDemo:Habilitar' = 'true'; 'DatosDemo:PasswordUsuarios' = $password }
    Write-Host 'Datos de demostración activados (supervisor@, vendedor@, vendedora2@, almacen@, facturacion@novatech.com).' -ForegroundColor Green
}

if ($GenerarPassword) {
    Write-Host ''
    Write-Host 'Contraseña generada (se muestra una sola vez; guárdala en tu gestor de contraseñas):' -ForegroundColor Yellow
    Write-Host "  $password"
    Write-Host ''
}
$password = $null

if ($OmitirBaseDatos) { return }

if (-not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) {
    throw 'SqlLocalDB no está instalado. Instala SQL Server 2025 Express LocalDB (winget install Microsoft.SQLServer.2025.Express).'
}
sqllocaldb start $instancia | Out-Null
if ($LASTEXITCODE -ne 0) { throw "No se pudo iniciar (localdb)\$instancia. Revisa 'sqllocaldb info $instancia'." }

if (-not (dotnet tool list --global | Select-String -SimpleMatch 'dotnet-ef')) {
    dotnet tool install --global dotnet-ef | Out-Null
}
dotnet ef database update -p $proyectoInfra -s $proyectoWeb --framework $Framework
if ($LASTEXITCODE -ne 0) { throw 'Falló la aplicación de migraciones.' }

Write-Host ''
Write-Host "Listo. Ejecuta: dotnet run --project src/NovaTech.Web --framework $Framework --launch-profile https" -ForegroundColor Green
Write-Host 'El administrador se crea al primer arranque en Development (AdminSeeder).'
Write-Host 'Si el administrador ya existía, cambiar el secreto NO cambia su contraseña en la base de datos.'
