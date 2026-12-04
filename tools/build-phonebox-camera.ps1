# Builds PhoneBox Camera (native/PhoneBoxCamera), the Windows 11 virtual camera's media source. The Windows agent
# carries the DLL when it exists at build time (PhoneBox.Agent.csproj) and installs it from Settings.
# Needs Visual Studio (or its Build Tools) with the C++ desktop tools and a Windows SDK of 10.0.22000 or later.
$ErrorActionPreference = 'Stop'
$proj = Resolve-Path (Join-Path $PSScriptRoot '..\native\PhoneBoxCamera')
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'Visual Studio with the C++ tools was not found' }
$msbuild = Get-ChildItem (Join-Path $vs 'MSBuild') -Recurse -Filter MSBuild.exe | Where-Object { $_.FullName -match '\\Bin\\amd64\\' } | Select-Object -First 1
if (-not $msbuild) { $msbuild = Get-ChildItem (Join-Path $vs 'MSBuild') -Recurse -Filter MSBuild.exe | Select-Object -First 1 }
# the newest C++ toolset this Visual Studio has (v143 for 2022, newer for later ones)
$toolset = Get-ChildItem (Join-Path $vs 'MSBuild\Microsoft\VC') -Directory |
  ForEach-Object { Get-ChildItem (Join-Path $_.FullName 'Platforms\x64\PlatformToolsets') -Directory -ErrorAction SilentlyContinue } |
  Where-Object Name -match '^v\d+$' | Sort-Object { [int]$_.Name.Substring(1) } | Select-Object -Last 1
if (-not $toolset) { throw 'no C++ toolset found' }
Write-Host "MSBuild: $($msbuild.FullName), toolset $($toolset.Name)"
$common = @("$proj\VirtualCameraMediaSource.vcxproj", "-p:SolutionDir=$proj\", '-p:Configuration=Release', '-p:Platform=x64',
  "-p:PlatformToolset=$($toolset.Name)", '-p:WindowsTargetPlatformVersion=10.0', '-nologo', '-v:minimal')
# packages.config (C++/WinRT, WIL) into native/PhoneBoxCamera/packages
& $msbuild.FullName @common -t:restore -p:RestorePackagesConfig=true
if ($LASTEXITCODE) { throw "restore failed ($LASTEXITCODE)" }
& $msbuild.FullName @common -t:build -p:CppWinRTPackage=true -m
if ($LASTEXITCODE) { throw "build failed ($LASTEXITCODE)" }
$dll = Join-Path $proj 'x64\Release\PhoneBoxCamera.dll'
if (-not (Test-Path $dll)) { throw "no $dll" }
Write-Host "built $dll ($((Get-Item $dll).Length) bytes)"
