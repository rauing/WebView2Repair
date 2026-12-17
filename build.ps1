$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path $root "src\WebView2Repair\WebView2Repair.csproj"
$out = Join-Path $root "artifacts\publish"

if (Test-Path $out) { Remove-Item -Recurse -Force $out }
dotnet publish $proj -c Release -r win-x86 -p:PublishAot=true -o $out
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$exe = Join-Path $out "WebView2Repair.exe"
if (-not (Test-Path $exe)) { throw "发布失败：未找到 $exe" }
$item = Get-Item $exe
Write-Host "已生成: $($item.FullName) ($($item.Length) 字节)"