param(
 [Parameter(Mandatory=$true)][string]$Runtime,
 [ValidateSet('modern','original','hybrid')][string]$Mode='modern'
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../assets')).Path
$program=(Resolve-Path -LiteralPath $Runtime).Path
if ([IO.Path]::GetExtension($program) -ne '.exe') {throw 'Select your installed JuLab.exe'}
& $program "--assets=$Mode" "--assets-root=$root"
