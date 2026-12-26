param([string]$Compiler = 'ISCC.exe', [switch]$ValidateOnly)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $number = ([xml](Get-Content Directory.Build.props -Raw)).Project.PropertyGroup.Alpha
    if ($number -notmatch '^[1-9][0-9]*$') { throw '无效的 Alpha 序号' }
    $stage = Join-Path $PSScriptRoot ".build/stage-$([guid]::NewGuid().ToString('N'))"
    $runtime = Join-Path $stage 'Runtime'
    dotnet publish App/AstralStation.Next.csproj -c Release --self-contained true -o $runtime
    if ($LASTEXITCODE) { throw '发布失败' }
    foreach ($file in @('AstralStation.Next.exe', 'AstralStation.Next.pri', 'Microsoft.ui.xaml.dll', 'coreclr.dll', 'Assets/App.ico', 'Assets/App.png')) {
        if (!(Test-Path -LiteralPath (Join-Path $runtime $file) -PathType Leaf)) { throw "缺少发布文件 $file" }
    }
    pwsh -NoProfile -File ./Installer/BuildLauncher.ps1 -Stage $stage -Number $number
    if ($LASTEXITCODE) { throw '启动程序生成失败' }
    $list = "$stage.iss"
    $files = foreach ($file in Get-ChildItem -LiteralPath $stage -File -Recurse | Sort-Object FullName) {
        $relative = [IO.Path]::GetRelativePath($stage, $file.FullName)
        $folder = [IO.Path]::GetDirectoryName($relative)
        $destination = if ($folder) { '{app}\' + $folder } else { '{app}' }
        $digest = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        $name = $relative.Replace("'", "''")
        'Source: "{0}"; DestDir: "{1}"; Flags: ignoreversion; Check: NeedsFile(''{2}'', ''{3}''); AfterInstall: CountWrite' -f $file.FullName, $destination, $name, $digest
    }
    [IO.File]::WriteAllLines($list, [string[]]$files, [Text.UTF8Encoding]::new($true))
    $options = @()
    if ($ValidateOnly) { $options += '/O-' }
    & $Compiler @options "/DNumber=$number" "/DFileList=$list" 'Installer/Setup.iss'
    if ($LASTEXITCODE) { throw '安装包生成失败' }
} finally {
    Pop-Location
}
