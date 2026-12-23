param([Parameter(Mandatory)][string]$Published,[Parameter(Mandatory)][string]$Out,[string]$Key)
$ErrorActionPreference="Stop"
$Published=(Resolve-Path -LiteralPath $Published).Path
$Out=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
if($Key){$Key=(Resolve-Path -LiteralPath $Key).Path}
elseif(Test-Path -LiteralPath "$Out/STORM.release.json"){throw "Choose a separate output folder for manual setup."}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
Push-Location "$PSScriptRoot/.."
try{
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$flags=@('/nologo','/utf8output','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/win32icon:storm.ico','/r:System.IO.Compression.dll','/r:System.IO.Compression.FileSystem.dll')
$flags+="/win32manifest:$pwd\setup\app.manifest"
$wpf="$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
$ui=@("/r:$wpf\PresentationFramework.dll","/r:$wpf\PresentationCore.dll","/r:$wpf\WindowsBase.dll","/r:System.Xaml.dll","/resource:$pwd\setup\Window.xaml,Window","/resource:$pwd\ui\art0.png,Art")
& $csc @flags /define:REMOVE "/out:$Published\Uninstall.exe" "$pwd\setup\Setup.cs"
if($LASTEXITCODE){throw 'uninstall build'}
$payload=Join-Path $Out ("payload-"+[guid]::NewGuid().ToString("N")+".zip")
[IO.Compression.ZipFile]::CreateFromDirectory($Published,$payload,[IO.Compression.CompressionLevel]::Optimal,$false)
$exe=Join-Path $Out 'STORM-Setup.exe'
try{& $csc @flags @ui "/resource:$payload,Payload" "/out:$exe" "$pwd\setup\Wizard.cs" "$pwd\setup\Setup.cs"
if($LASTEXITCODE){throw 'setup build'}}finally{Remove-Item -LiteralPath $payload}
$v=(Get-Item "$Published/STORM.exe").VersionInfo.ProductVersion.Split('+')[0]
$len=(Get-Item $exe).Length
$hash=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash
if(!$Key){Write-Output "Manual setup for $v / $len bytes";return}
$rsa=[Security.Cryptography.RSA]::Create()
try{
$read=0
$rsa.ImportPkcs8PrivateKey([IO.File]::ReadAllBytes($Key),[ref]$read)
if(!(Get-Content ReleaseKey.cs -Raw).Contains([Convert]::ToBase64String($rsa.ExportSubjectPublicKeyInfo()))){throw 'Wrong publisher'}
$payload=[Text.Encoding]::UTF8.GetBytes(("STORM",$v,$len,$hash -join [char]10))
$sig=$rsa.SignData($payload,[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
[ordered]@{Version=$v;Size=$len;Hash=$hash;Signature=[Convert]::ToBase64String($sig)}|ConvertTo-Json -Compress|Set-Content -Encoding utf8NoBOM -LiteralPath "$Out/STORM.release.json"
}finally{$rsa.Dispose()}
Write-Output "Release $v / $len bytes"
}finally{Pop-Location}
