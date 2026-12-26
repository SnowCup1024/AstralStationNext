param([string]$Stage, [int]$Number)
$ErrorActionPreference = 'Stop'
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw '需要 Visual Studio C++ x64 生成工具' }
& "$vs\Common7\Tools\Launch-VsDevShell.ps1" -Arch amd64 -HostArch amd64 -SkipAutomaticLocation
$exe = Join-Path $Stage 'AstralStation.Next.exe'
rc.exe /nologo "/dNUMBER=$Number" "/fo$Stage.res" Installer/Launcher.rc
if ($LASTEXITCODE) { throw '启动程序资源编译失败' }
cl.exe /nologo /std:c++17 /utf-8 /EHsc /O1 /MT /W4 /WX "/Fo$Stage.obj" "/Fe$exe" Installer/Launcher.cpp "$Stage.res" user32.lib /link /SUBSYSTEM:WINDOWS
if ($LASTEXITCODE) { throw '启动程序编译失败' }
if ((Get-Item -LiteralPath $exe).VersionInfo.ProductVersion -ne "Alpha$Number") { throw '启动程序版本错误' }
