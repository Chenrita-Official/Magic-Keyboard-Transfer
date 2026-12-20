param([string]$ISCC, [switch]$AppOnly)
$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path $compiler)) { $compiler = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
    & $compiler /nologo /r:System.Web.Extensions.dll /target:winexe /out:dist\Update.exe src\runner.cs src\Updates.cs
    if ($LASTEXITCODE) { throw "Updater compilation failed" }
    & $compiler /nologo /r:System.Web.Extensions.dll /target:winexe /resource:dist\Update.exe,Update.exe /win32manifest:src\dpi.manifest /win32icon:assets\keyboard.ico "/out:dist\Magic Keyboard Transfer.exe" src\MagicKeyboardTransfer.cs src\Updates.cs
    if ($LASTEXITCODE) { throw "App compilation failed" }
    if ($AppOnly) { return }
    if (!$ISCC) {
        $ISCC = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    }
    if (!$ISCC) { throw "Provide -ISCC with the full path to ISCC.exe" }
    & $ISCC installer\setup.iss
    if ($LASTEXITCODE) { throw "Installer compilation failed" }
    Get-FileHash dist\*-Setup.exe -Algorithm SHA256
} finally {
    Pop-Location
}

