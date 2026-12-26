$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
if ($env:OS -ne 'Windows_NT' -or ![Environment]::Is64BitOperatingSystem) { throw 'Requires Windows x64' }
foreach ($folder in 'src','tests','config','docs','log\Codex','log\Skydive','log\Benchmarks','log\Bugs','releases'){
 New-Item -ItemType Directory -Path $folder -Force | Out-Null
}
$dotnet=(Get-Command dotnet.exe -ErrorAction SilentlyContinue).Source
if (!$dotnet) {$dotnet="$env:ProgramFiles\dotnet\dotnet.exe"}
function Invoke-DotNetChecked { & $dotnet @args; if($LASTEXITCODE){throw "dotnet $args failed"} }
$PSVersionTable.PSVersion.ToString()
Get-PSDrive -Name (Get-Location).Drive.Name | Format-Table Name,Free
foreach($class in 'Win32_OperatingSystem','Win32_Processor','Win32_VideoController','Win32_SoundDevice','Win32_DesktopMonitor','Win32_PhysicalMemory'){
 Get-CimInstance $class | Select-Object Caption,Version,Capacity | Format-Table
}
Get-CimInstance Win32_PnPEntity -Filter "PNPClass='AudioEndpoint' OR PNPClass='Monitor'" | Format-Table Name,Status
if(Get-Command git.exe -ErrorAction SilentlyContinue){git.exe --version; if($LASTEXITCODE){throw 'git check failed'}}
Invoke-DotNetChecked --info
Invoke-DotNetChecked --list-sdks
Invoke-DotNetChecked --list-runtimes
Invoke-DotNetChecked new list wpf
Get-ChildItem "$(Split-Path $dotnet)\packs\Microsoft.WindowsDesktop.App.Ref" -Name
Invoke-DotNetChecked restore .\OneDive.sln --configfile .\NuGet.Config
Invoke-DotNetChecked build .\OneDive.sln -c Release --no-restore
if(Test-Path .\tests\Checks.csproj){Invoke-DotNetChecked run --project .\tests\Checks.csproj -c Release --no-build}
$proc=Start-Process -FilePath (Resolve-Path '.\src\bin\Release\net10.0-windows\win-x64\OneDive.exe').Path -ArgumentList '--smoke' -WindowStyle Hidden -PassThru
if(!$proc.WaitForExit(15000)){throw 'startup timed out'}
if($proc.ExitCode -ne 0){throw 'startup failed'}
'Startup OK'
