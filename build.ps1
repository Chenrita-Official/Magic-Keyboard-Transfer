param([string]$ISCC, [switch]$AppOnly, [string]$Thumbprint)
$ErrorActionPreference = "Stop"
Push-Location $PSScriptRoot
function Sign-ReleaseFile([string]$File) {
    $item=Get-Item -LiteralPath $File
    if($Thumbprint) {
        $null=Set-AuthenticodeSignature -FilePath $item.FullName -Certificate $cert -HashAlgorithm SHA256
        if((Get-AuthenticodeSignature $item.FullName).SignerCertificate.Thumbprint -ne $Thumbprint){throw "Signing failed"}
    }
    $hash=(Get-FileHash -LiteralPath $item.FullName).Hash.ToLowerInvariant()
    $message=[Text.Encoding]::UTF8.GetBytes("MKT-v1`n"+$item.Name+"`n"+$hash)
    $signature=$key.SignData($message,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllBytes($item.FullName+".sig",$signature)
}
try {
    New-Item -ItemType Directory -Force dist | Out-Null
    $integrity=Get-Content src\Integrity.cs -Raw
    if($Thumbprint) {
        $cert=Get-Item "Cert:\CurrentUser\My\$Thumbprint"
        $key=[Security.Cryptography.X509Certificates.RSACertificateExtensions]::GetRSAPrivateKey($cert)
        $modulus=[Convert]::ToBase64String($key.ExportParameters($false).Modulus)
        if(!$integrity.Contains($modulus)){throw "Wrong release key"}
    } else {
        Write-Warning "Local developer build with temporary verification key"
        $key=[Security.Cryptography.RSACng]::new(3072)
        $modulus=[Convert]::ToBase64String($key.ExportParameters($false).Modulus)
        $integrity=$integrity -replace 'const string Modulus = "[^"]+";',('const string Modulus = "'+$modulus+'";')
    }
    $integrity | Set-Content dist\Integrity.cs -Encoding UTF8
    $compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if(!(Test-Path $compiler)){$compiler="$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"}
    $common=@('/nologo','/target:winexe','/r:System.Web.Extensions.dll')
    & $compiler @common /out:dist\Update.exe src\runner.cs src\Updates.cs dist\Integrity.cs
    if($LASTEXITCODE){throw "Updater compilation failed"}
    Sign-ReleaseFile dist\Update.exe
    & $compiler @common /resource:dist\Update.exe,Update.exe /resource:dist\Update.exe.sig,Update.exe.sig /win32manifest:src\dpi.manifest /win32icon:assets\keyboard.ico "/out:dist\Magic Tray Tool.exe" src\MagicKeyboardTransfer.cs src\Headsets.cs src\FrameView.cs src\Updates.cs dist\Integrity.cs
    if($LASTEXITCODE){throw "App compilation failed"}
    Sign-ReleaseFile "dist\Magic Tray Tool.exe"
    if($AppOnly){return}
    & $compiler @common /win32icon:assets\keyboard.ico "/out:dist\Magic Keyboard Transfer.exe" src\LegacyLauncher.cs dist\Integrity.cs
    if($LASTEXITCODE){throw "Upgrade launcher compilation failed"}
    Sign-ReleaseFile "dist\Magic Keyboard Transfer.exe"
    if(!$ISCC){
        $ISCC=@("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe","$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object {Test-Path $_} | Select-Object -First 1
    }
    if(!$ISCC){throw "Specify -ISCC"}
    & $ISCC installer\setup.iss
    if($LASTEXITCODE){throw "Installer compilation failed"}
    $name=((Select-String '^OutputBaseFilename=' installer\setup.iss).Line.Split('=')[1])+'.exe'
    Sign-ReleaseFile "dist\$name"
    $hash=(Get-FileHash "dist\$name").Hash.ToLowerInvariant()
    "$hash  $name" | Set-Content "dist\$name.sha256" -Encoding ascii
    # The pre-rename updater validates the exact asset name and detached signature.
    $legacy=$name.Replace("MagicTrayTool-","MagicKeyboardTransfer-")
    Copy-Item "dist\$name" "dist\$legacy" -Force
    $message=[Text.Encoding]::UTF8.GetBytes("MKT-v1`n"+$legacy+"`n"+$hash)
    $sig=$key.SignData($message,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot "dist\$legacy.sig"),$sig)
    "$hash  $legacy" | Set-Content "dist\$legacy.sha256" -Encoding ascii
} finally {
    if($key){$key.Dispose()}
    Pop-Location
}

