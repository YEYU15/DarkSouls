$ErrorActionPreference = 'Stop'
$root = Join-Path $PSScriptRoot '发布内容'
if (!(Test-Path -LiteralPath (Join-Path $root 'manifest.json'))) {
    throw '请先在 Unity 发布原素瓶 V2。'
}
$python = Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
if (!(Test-Path -LiteralPath $python)) { $python = (Get-Command python -ErrorAction Stop).Source }
& $python -m http.server 18765 --bind 127.0.0.1 --directory $root
exit $LASTEXITCODE
