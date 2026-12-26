param([string]$Compiler = 'ISCC.exe')
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $number = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Alpha
    if ($number -notmatch '^[1-9][0-9]*$') { throw '无效的 Alpha 序号' }
    $stage = Join-Path $PSScriptRoot ".build/stage-$([guid]::NewGuid().ToString('N'))"
    dotnet publish App/AstralStation.Next.csproj -c Release --self-contained true -o $stage
    if ($LASTEXITCODE) { throw '发布失败' }
    foreach ($file in @('AstralStation.Next.exe', 'AstralStation.Next.pri', 'Microsoft.ui.xaml.dll', 'coreclr.dll', 'Assets/App.ico', 'Assets/App.png')) {
        if (!(Test-Path -LiteralPath (Join-Path $stage $file) -PathType Leaf)) { throw "缺少发布文件 $file" }
    }
    & $Compiler "/DNumber=$number" "/DStage=$stage" 'Installer/Setup.iss'
    if ($LASTEXITCODE) { throw '安装包生成失败' }
} finally {
    Pop-Location
}
