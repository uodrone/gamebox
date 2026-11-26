# SnowCraft (отдельная версия) в IIS — docs/STANDALONE-NATIVE.md.
# Создаёт пул приложений и сайт игры на папке, собранной build-package.mjs, и (по желанию) сайт со страницей проверки встраивания.
# Запуск от администратора из корня репозитория (Windows PowerShell 5.1 или PowerShell 7):
#   powershell -ExecutionPolicy Bypass -File deploy\native\iis-setup.ps1
# Повторный запуск безопасен: существующие пул и сайты обновляются, а не создаются заново.
param(
    [string]$SitePath = (Join-Path $PSScriptRoot 'out\snowcraft'),
    [string]$EmbedPath = (Join-Path $PSScriptRoot 'out\embed-test'),
    [string]$Name = 'SnowCraft',
    [int]$Port = 8090,
    [int]$EmbedPort = 8091,
    [string]$HostName = '',
    [switch]$NoEmbedTest,
    [switch]$InstallIisFeatures
)

$ErrorActionPreference = 'Stop'

function Assert-Administrator {
    $principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        throw 'Запустите PowerShell от имени администратора.'
    }
}

function Install-IisFeatures {
    $features = 'IIS-WebServerRole', 'IIS-WebServer', 'IIS-CommonHttpFeatures', 'IIS-StaticContent', 'IIS-DefaultDocument',
        'IIS-HttpErrors', 'IIS-RequestFiltering', 'IIS-WebSockets', 'IIS-ManagementConsole'
    Enable-WindowsOptionalFeature -Online -All -NoRestart -FeatureName $features | Out-Null
}

function Test-Prerequisites {
    $problems = @()
    if (-not (Test-Path "$env:windir\System32\inetsrv\appcmd.exe")) {
        $problems += 'IIS не установлен: запустите скрипт с ключом -InstallIisFeatures или включите «Службы IIS» в компонентах Windows.'
    }
    elseif (-not (Test-Path "$env:windir\System32\inetsrv\iiswsock.dll")) {
        $problems += 'Нет компонента IIS «Протокол WebSocket» (дуэли не заработают): ключ -InstallIisFeatures или компоненты Windows → IIS → Компоненты разработки приложений.'
    }
    if (-not (Test-Path "$env:ProgramFiles\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll")) {
        $problems += 'Нет модуля ASP.NET Core: установите ASP.NET Core Hosting Bundle для .NET 10 (https://dotnet.microsoft.com/download/dotnet/10.0, «Hosting Bundle»), затем перезапустите IIS: net stop was /y; net start w3svc'
    }
    if (-not (Test-Path (Join-Path $SitePath 'GameBox.Server.dll'))) {
        $problems += "Нет сборки в $SitePath`: сначала node deploy/native/build-package.mjs"
    }
    if ($problems.Count) {
        $problems | ForEach-Object { Write-Host "✗ $_" -ForegroundColor Red }
        exit 1
    }
}

function Invoke-AppCmd {
    $output = & "$env:windir\System32\inetsrv\appcmd.exe" @args
    if ($LASTEXITCODE -ne 0) { throw "appcmd $($args -join ' '): $output" }
    $output
}

function Test-AppCmdObject([string]$Kind, [string]$ObjectName) {
    $found = & "$env:windir\System32\inetsrv\appcmd.exe" list $Kind "/name:$ObjectName" 2>$null
    return [bool]$found
}

function Set-AppPool([string]$PoolName) {
    if (-not (Test-AppCmdObject 'apppool' $PoolName)) { Invoke-AppCmd add apppool "/name:$PoolName" | Out-Null }
    # без .NET Framework; всегда запущен и не перезапускается по расписанию: комнаты дуэлей живут в памяти процесса,
    # а перекрывающийся перезапуск поднял бы второй процесс со своими комнатами
    Invoke-AppCmd set apppool "/apppool.name:$PoolName" '/managedRuntimeVersion:' '/startMode:AlwaysRunning' `
        '/processModel.idleTimeout:00:00:00' '/recycling.periodicRestart.time:00:00:00' `
        '/recycling.disallowOverlappingRotation:true' | Out-Null
}

function Set-Site([string]$SiteName, [string]$PoolName, [string]$Path, [int]$SitePort) {
    $binding = "http/*:${SitePort}:$HostName"
    if (Test-AppCmdObject 'site' $SiteName) {
        Invoke-AppCmd set site "/site.name:$SiteName" "/bindings:$binding" | Out-Null
        Invoke-AppCmd set vdir "/vdir.name:$SiteName/" "/physicalPath:$Path" | Out-Null
    }
    else {
        Invoke-AppCmd add site "/name:$SiteName" "/bindings:$binding" "/physicalPath:$Path" | Out-Null
    }
    Invoke-AppCmd set app "/app.name:$SiteName/" "/applicationPool:$PoolName" | Out-Null
    # файлы сайта читает пул: и сервер игр, и статика (анонимный вход — от имени пула, а не IUSR)
    Invoke-AppCmd set config $SiteName '/section:system.webServer/security/authentication/anonymousAuthentication' `
        '/userName:' '/commit:apphost' | Out-Null
    & icacls $Path /grant "IIS AppPool\${PoolName}:(OI)(CI)RX" /T /Q | Out-Null
    & "$env:windir\System32\inetsrv\appcmd.exe" start site "/site.name:$SiteName" 2>$null | Out-Null # уже запущен — не ошибка
}

Assert-Administrator
if ($InstallIisFeatures) { Install-IisFeatures }
$SitePath = (Resolve-Path $SitePath -ErrorAction SilentlyContinue).Path
if (-not $SitePath) { $SitePath = 'не найдена' }
Test-Prerequisites

Set-AppPool $Name
Set-Site $Name $Name $SitePath $Port
$hostPart = if ($HostName) { $HostName } else { 'localhost' }
Write-Host "✓ Сайт $Name`: http://${hostPart}:$Port/  ($SitePath)" -ForegroundColor Green

if (-not $NoEmbedTest -and (Test-Path $EmbedPath)) {
    $embedName = "$Name-embed-test"
    Set-AppPool $embedName
    Set-Site $embedName $embedName (Resolve-Path $EmbedPath).Path $EmbedPort
    Write-Host "✓ Страница со встроенной игрой: http://${hostPart}:$EmbedPort/" -ForegroundColor Green
}
