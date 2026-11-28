param([int]$Port=8879,[switch]$NoBrowser)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$scratch=Join-Path $repo 'artifacts/city-history-demo'
New-Item -ItemType Directory -Force -Path $scratch | Out-Null
$ready=$false
try{$health=Invoke-RestMethod "http://127.0.0.1:$Port/demo-health" -TimeoutSec 2;$ready=$health.demo -eq 'worldgen-city-history'}catch{}
if(!$ready){
    if(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue){throw "Port $Port belongs to another service. Choose a different -Port."}
    $server=Start-Process -FilePath (Get-Command python).Source -ArgumentList @(('"'+(Join-Path $PSScriptRoot 'serve.py')+'"'),'--port',"$Port") -WorkingDirectory $repo -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $scratch 'server.log') -RedirectStandardError (Join-Path $scratch 'server-errors.log')
    $server.Id | Set-Content -LiteralPath (Join-Path $scratch 'server.pid')
    for($attempt=0;$attempt -lt 20;$attempt++){
        try{$health=Invoke-RestMethod "http://127.0.0.1:$Port/demo-health" -TimeoutSec 1;$ready=$health.demo -eq 'worldgen-city-history'}catch{}
        if($ready){break};Start-Sleep -Milliseconds 200
    }
    if(!$ready){throw 'Demo server did not become ready; inspect artifacts/city-history-demo/server-errors.log'}
}
$url="http://127.0.0.1:$Port/experiments/city-history/"
if(!$NoBrowser){
    Add-Type -AssemblyName System.Windows.Forms
    $screen=[System.Windows.Forms.Screen]::AllScreens | Sort-Object {$_.Bounds.X} -Descending | Select-Object -First 1
    $x=$screen.WorkingArea.X+15;$y=$screen.WorkingArea.Y+15;$width=$screen.WorkingArea.Width-30;$height=$screen.WorkingArea.Height-30
    $chrome=@('C:/Program Files/Google/Chrome/Application/chrome.exe','C:/Program Files (x86)/Google/Chrome/Application/chrome.exe') | Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
    if(!$chrome){throw 'Chrome was not found'}
    # A separate disposable browser profile leaves the owner's existing tabs alone.
    $profile=Join-Path $scratch 'review-browser'
    Start-Process -FilePath $chrome -ArgumentList @(('--user-data-dir="'+$profile+'"'),'--no-first-run','--no-default-browser-check','--new-window',"--window-position=$x,$y","--window-size=$width,$height",$url) -WindowStyle Normal | Out-Null
}
Write-Output $url
