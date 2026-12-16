$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item -Type Directory -Force build,dist,build/portable | Out-Null
& $compiler /nologo /optimize+ /target:winexe /resource:src\roles.png,roles.png /out:build\portable\MicDot.exe src\MicDot.cs
if($LASTEXITCODE){throw 'Compile failed'}
$test=New-Item -Type Directory ("build/check-"+[guid]::NewGuid().ToString('N'))
$p=Start-Process -FilePath "$PSScriptRoot/build/portable/MicDot.exe" -WorkingDirectory $test.FullName -ArgumentList test -WindowStyle Hidden -Wait -PassThru
if($p.ExitCode -or !(Test-Path "$test/test.txt")){throw 'Test failed'}
Get-Content "$test/test.txt" -Encoding UTF8
Copy-Item LICENSE,README.md build/portable
Compress-Archive -LiteralPath build/portable/MicDot.exe,build/portable/LICENSE,build/portable/README.md -DestinationPath dist/MicDot-Windows.zip -Force
$sha=(Get-FileHash dist/MicDot-Windows.zip -Algorithm SHA256).Hash
"$sha  MicDot-Windows.zip" | Set-Content dist/SHA256SUMS.txt -Encoding ascii
$sha

