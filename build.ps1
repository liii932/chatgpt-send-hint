param(
    [string]$Sdk = 'D:\Tool\dotnet-sdk-10.0',
    [string]$OutDir = (Join-Path $PSScriptRoot 'build'),
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$runtime = Join-Path $Sdk 'dotnet.exe'
$csc = Join-Path $Sdk 'sdk\10.0.400\Roslyn\bincore\csc.dll'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$common = @('/nologo', '/noconfig', '/nostdlib+', '/deterministic+', '/langversion:latest', '/optimize+', '/debug-', '/platform:x64', '/utf8output', '/codepage:65001')
foreach ($ref in 'mscorlib','System','System.Core','System.Drawing','System.Windows.Forms') {
    $common += "/r:$framework\$ref.dll"
}
New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
function Build-SendHintProgram([string[]]$Options) {
    & $runtime $csc @common @Options
    if ($LASTEXITCODE -ne 0) { throw '编译失败。' }
}

Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    $sources = @('Arrow.cs','Bubble.cs','Hint.cs','HintEditor.cs','MessageStore.cs','Program.cs')
    if ($Test) {
        Build-SendHintProgram (@('/target:exe',"/out:$OutDir\Checks.exe",'/main:Checks','/win32manifest:app.manifest','..\tests\Checks.cs','..\tests\SettingsChecks.cs') + $sources)
        & "$OutDir\Checks.exe"
        if ($LASTEXITCODE -ne 0) { throw '测试未通过。' }
    } else {
        Build-SendHintProgram @('/target:exe',"/out:$OutDir\IconMaker.exe",'IconMaker.cs')
        & "$OutDir\IconMaker.exe" "$OutDir\SendHint.ico"
        if ($LASTEXITCODE -ne 0) { throw '生成图标失败。' }
        Build-SendHintProgram (@('/target:winexe',"/out:$OutDir\SendHint.exe","/win32icon:$OutDir\SendHint.ico",'/win32manifest:app.manifest') + $sources)
        $program = Join-Path $PSScriptRoot '发送提示.exe'
        $built = Join-Path $OutDir 'SendHint.exe'
        if (!(Test-Path -LiteralPath $program -PathType Leaf) -or
            (Get-FileHash -LiteralPath $built).Hash -ne (Get-FileHash -LiteralPath $program).Hash) {
            Copy-Item -LiteralPath $built -Destination $program
        }
        Write-Output "程序已就绪 $program"
    }
} finally { Pop-Location }
