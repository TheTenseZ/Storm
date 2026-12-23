param([Parameter(Mandatory)][string]$Published,[Parameter(Mandatory)][string]$Out,[string]$Repository="")
$ErrorActionPreference="Stop"
$Published=(Resolve-Path -LiteralPath $Published).Path
$Out=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
if(Test-Path "$Out/.storm-install"){throw 'Choose an empty staging directory, not an installation.'}
if($Published -eq $Out -or $Out.StartsWith("$Published\",[StringComparison]::OrdinalIgnoreCase)){throw 'Use a separate destination'}
foreach($sub in 'bin','tools','licenses'){New-Item -ItemType Directory -Force -Path "$Out/$sub" | Out-Null}
foreach($file in Get-ChildItem -LiteralPath $Published){
    $dir=switch -Regex ($file.Name){
       '^(ui|README\.txt|GitHub\.txt)$' { $Out;break }
       '^(PresentMon|STORM\.Link)\.exe$' { "$Out/tools";break }
       '\.txt$' { "$Out/licenses";break }
       '^Uninstall\.exe$' { $null;break }
       default { "$Out/bin" }
    }
    if($dir){Copy-Item -LiteralPath $file.FullName -Destination $dir -Force -Recurse}
}
if($Repository){
    if($Repository -notmatch '^[a-zA-Z0-9-]+/[a-zA-Z0-9_.-]+$'){throw 'Expected owner/repo'}
    Set-Content -LiteralPath "$Out/GitHub.txt" -Value $Repository -Encoding utf8NoBOM
}
$csc="$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /utf8output /target:winexe /platform:x64 /optimize+ /codepage:65001 "/win32icon:$PSScriptRoot\..\storm.ico" "/win32manifest:$PSScriptRoot\app.manifest" "/out:$Out\STORM.exe" "$PSScriptRoot\Launcher.cs"
if($LASTEXITCODE){throw 'launcher build'}
$check=Start-Process -FilePath "$Out\STORM.exe" -ArgumentList '--verify-layout' -WindowStyle Hidden -PassThru -Wait
if($check.ExitCode){throw "Layout check failed: $($check.ExitCode)"}
Write-Output 'Launcher, runtime, SDL3, WebView2, helpers and ui found'
