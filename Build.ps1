[CmdletBinding()]
param([switch]$CheckSensor)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $csc)) { throw '64-bit .NET Framework compiler not found.' }
    New-Item -ItemType Directory -Force -Path bin | Out-Null
    $common = @('/nologo', '/codepage:65001', '/platform:x64', '/r:System.Management.dll',
                '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', 'Multi.cs', 'Sensor.cs', 'Reader.cs', 'Writer.cs')
    & $csc /target:exe /main:Verify /out:bin\PolicyTests.exe @common testmulti.cs
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    if ($CheckSensor) { & .\bin\PolicyTests.exe --sensor } else { & .\bin\PolicyTests.exe }
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
    & $csc /nologo /target:exe /platform:x64 /r:System.Drawing.dll /out:bin\AppIcon.exe AppIcon.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon generator build failed.' }
    & .\bin\AppIcon.exe bin\Y9000P-Multi.ico
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
    & $csc /target:winexe /win32icon:bin\Y9000P-Multi.ico /win32manifest:app.manifest /optimize+ /out:bin\Y9000P-Multi.exe @common
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
    Write-Output 'Built bin\Y9000P-Multi.exe'
} finally {
    Pop-Location
}
