# Compila hotel.exe e coloca o seu base64 dentro de HotelFilipe.html.
# Uso: powershell -ExecutionPolicy Bypass -File build-hotel-exe.ps1
$ErrorActionPreference = 'Stop'

$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
$htmlPath = Join-Path $dir 'HotelFilipe.html'
$csPath = Join-Path $dir 'hotel-launcher.cs'
$exePath = Join-Path $dir 'hotel.exe'

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw 'Compilador C# (.NET Framework) não encontrado.' }

$utf8 = New-Object System.Text.UTF8Encoding($false)
$raw = [System.IO.File]::ReadAllText($htmlPath, [System.Text.Encoding]::UTF8)
$needle = "const EXE_B64='"
$start = $raw.IndexOf($needle)
if ($start -lt 0) { throw "Marcador '$needle' não encontrado no HTML." }
$valueStart = $start + $needle.Length
$end = $raw.IndexOf("';", $valueStart)
if ($end -lt 0) { throw 'Fim do valor de EXE_B64 não encontrado.' }

# Cópia embebida: marcador em vez do base64. O exe substitui-o por si próprio ao arrancar.
$embed = $raw.Substring(0, $valueStart) + '__EXE_B64__' + $raw.Substring($end)
$embedPath = Join-Path $env:TEMP 'HotelFilipe.embed.html'
[System.IO.File]::WriteAllText($embedPath, $embed, $utf8)

$cscArgs = @(
  '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/debug-',
  "/out:$exePath",
  "/resource:$embedPath,HotelFilipe.html",
  '/reference:System.dll',
  '/reference:System.Core.dll',
  '/reference:System.Windows.Forms.dll',
  '/reference:System.Drawing.dll',
  $csPath
)
& $csc @cscArgs
Remove-Item $embedPath -ErrorAction SilentlyContinue
if ($LASTEXITCODE -ne 0) { throw "Falha na compilação (código $LASTEXITCODE)." }

$bytes = [System.IO.File]::ReadAllBytes($exePath)
if ($bytes.Length -lt 2 -or $bytes[0] -ne 77 -or $bytes[1] -ne 90) { throw 'O ficheiro gerado não é um executável PE.' }
$b64 = [Convert]::ToBase64String($bytes)
$final = $raw.Substring(0, $valueStart) + $b64 + $raw.Substring($end)
[System.IO.File]::WriteAllText($htmlPath, $final, $utf8)

Write-Host "hotel.exe criado: $($bytes.Length) bytes"
Write-Host "HotelFilipe.html atualizado com o download ($($b64.Length) caracteres base64)."
