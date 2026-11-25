<#
.SYNOPSIS
  Inyecta en RabbitMQ los dos casos que el flujo normal no produce, para la demo de la Parte 3:
  un duplicado (mismo MessageId) y un mensaje poison (JSON roto).

.DESCRIPTION
  Es un envoltorio de los comandos del Worker (--publicar-duplicado / --publicar-poison). Publica en el exchange
  real novatech.ventas con la misma routing key que la Web. Requiere RabbitMQ arriba (docker compose up -d) y
  la base de datos de la Web (para tomar el contenido exacto del último evento publicado).

.EXAMPLE
  ./scripts/publicar-mensaje.ps1 -Tipo Duplicado
  ./scripts/publicar-mensaje.ps1 -Tipo Duplicado -EventoId 3f2c0a52-0f7e-4f0e-9c1b-0d6f6f7f1a11
  ./scripts/publicar-mensaje.ps1 -Tipo Poison
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateSet('Duplicado', 'Poison')]
    [string]$Tipo,

    # Solo para Duplicado: evento a republicar. Sin valor se usa el último evento publicado del outbox.
    [guid]$EventoId,

    # El Worker es multi-destino (net8.0;net10.0): dotnet run exige elegir uno.
    [string]$Framework = 'net8.0'
)

$ErrorActionPreference = 'Stop'
$proyecto = Join-Path $PSScriptRoot '..\src\NovaTech.Worker\NovaTech.Worker.csproj'

$argumentos = @('run', '--project', $proyecto, '--framework', $Framework, '--')
if ($Tipo -eq 'Duplicado') {
    $argumentos += '--publicar-duplicado'
    if ($EventoId) { $argumentos += $EventoId.ToString() }
} else {
    $argumentos += '--publicar-poison'
}

& dotnet @argumentos
exit $LASTEXITCODE
