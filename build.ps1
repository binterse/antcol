param([switch]$Test,[switch]$Preview,[switch]$DesktopTest,[switch]$WeatherTest,[switch]$RebuildIcon)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
New-Item -ItemType Directory -Force artifacts | Out-Null
$fw="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$winmd="$env:WINDIR\System32\WinMetadata"
$compiler=Join-Path $fw 'csc.exe'
$opts=@('/nologo','/utf8output','/codepage:65001','/platform:x64','/optimize+','/win32manifest:app.manifest','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Runtime.Serialization.dll','/r:System.Net.Http.dll',"/r:$fw\System.Runtime.WindowsRuntime.dll","/r:$fw\System.Runtime.dll","/r:$fw\System.Threading.Tasks.dll","/r:$fw\System.Runtime.InteropServices.WindowsRuntime.dll","/r:$winmd\Windows.Devices.winmd","/r:$winmd\Windows.Foundation.winmd")
$opts+="/unsafe"
foreach($asset in "landscape","meadow","moss","dune","winter"){$opts+="/resource:assets\$asset.png,$asset.png"}
function Invoke-AntcolCompiler([string[]]$Arguments){
    & $compiler @Arguments
    if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
}
if($RebuildIcon){
    Invoke-AntcolCompiler @('/nologo','/out:artifacts\IconBuilder.exe','/r:System.Drawing.dll','tests\IconBuilder.cs','src\Mark.cs')
    & .\artifacts\IconBuilder.exe
    if($LASTEXITCODE -ne 0){throw 'Icon generation failed'}
}
$opts+="/win32icon:assets\ant.ico"
Invoke-AntcolCompiler ($opts+@('/target:winexe','/out:artifacts\Antcol.exe','/main:Antcol.Program','src\*.cs'))
if(Get-Process -Name Antcol -ErrorAction SilentlyContinue | Where-Object Path -eq (Join-Path $PSScriptRoot 'Antcol.exe')){
    Write-Output 'The desktop copy is running. New build available as artifacts\Antcol.exe'
}else{
    Copy-Item -LiteralPath artifacts\Antcol.exe -Destination .\Antcol.exe -Force
    Write-Output 'Built Antcol.exe'
}
if($Test -or $Preview -or $DesktopTest -or $WeatherTest){
    Invoke-AntcolCompiler ($opts+@('/target:exe','/out:artifacts\Checks.exe','/main:Antcol.Checks','src\*.cs','tests\*.cs'))
    & .\artifacts\Checks.exe "test=$Test" "preview=$Preview" "desktop=$DesktopTest" "weather=$WeatherTest"
    if($LASTEXITCODE -ne 0){throw 'Checks failed'}
}
