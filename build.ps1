param([switch] $Test)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    if (!(Test-Path -LiteralPath $csc)) {throw 'Windows x64 ve .NET Framework 4.8 gereklidir.'}
    New-Item -ItemType Directory -Force -Path .\dist | Out-Null
    & $csc /nologo /target:winexe /platform:x64 /codepage:65001 /optimize+ /win32icon:moon.ico /reference:System.IO.Compression.dll /reference:System.Web.Extensions.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Management.dll '/out:dist\parlak i2.exe' ParlakI2.cs MonitorControl.cs Modes.cs Updates.cs
    if ($LASTEXITCODE -ne 0) {throw 'Derleme başarısız.'}
    Copy-Item -LiteralPath .\Kullanim.txt -Destination .\dist\Kullanim.txt -Force
    Copy-Item -LiteralPath .\LICENSE.md -Destination .\dist\LICENSE.md -Force
    if ($Test) {
        $result = Start-Process -FilePath "$PSScriptRoot\dist\parlak i2.exe" -ArgumentList '--test' -Wait -PassThru -WindowStyle Hidden
        if ($result.ExitCode -ne 0) {throw 'Test başarısız.'}
        Write-Output 'Testler geçti.'
    }
} finally { Pop-Location }
