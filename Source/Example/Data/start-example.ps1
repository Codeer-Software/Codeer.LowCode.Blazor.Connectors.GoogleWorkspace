#Requires -Version 7.0
<#
.SYNOPSIS
    サンプルアプリ (Source/Example) を起動する。

.DESCRIPTION
    Google スプレッドシートの接続文字列は環境変数 ConnectionStrings__GoogleSheets でアプリに渡す (appsettings には書かない)。
    -Mock のときは、モック (Source/GoogleWorkspace.Mock。先に起動しておく) につなぐ接続文字列を作る (サービス アカウントの鍵はその場で作る使い捨て)。
    -Mock でなければ、デザイナの設定 (Design/designer.settings.Development.json) の ConnectionStrings:GoogleSheets を使い、無ければ既にある環境変数を使う。
    接続文字列は表示しない。

    先に Docs/Example.md の手順 (DB・デプロイ) を済ませておく。止めるときは Ctrl+C。

    リポジトリを取り直した後の最初の起動では、差分なしでビルドし直す (前のビルドの中間ファイルが残ったまま差分ビルドをすると、
    ブラウザが読む .wasm が 404 になることがあるため)。ビルドしたコミットを LowCodeApp.Server/obj に覚えておき、変わっていたらビルドし直す。

.PARAMETER Port
    アプリのポート (既定 5085)。

.PARAMETER Mock
    モックにつなぐ (Google のアカウントなしで試す)。

.PARAMETER MockUrl
    -Mock のときのモックの URL (既定 http://localhost:5091。モックの既定のポート)。

.PARAMETER Rebuild
    差分なしでビルドし直してから起動する (画面が真っ白・.wasm が 404 のとき)。
#>
[CmdletBinding()]
param(
    [int] $Port = 5085,
    [switch] $Mock,
    [string] $MockUrl = 'http://localhost:5091',
    [switch] $Rebuild
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'

$exampleDirectory = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $exampleDirectory 'Design/designer.settings.Development.json'

if ($Mock) {
    #モックは鍵の形だけを見る (署名は確かめない)。使い捨ての鍵を一時フォルダに作る
    $keyDirectory = Join-Path ([System.IO.Path]::GetTempPath()) 'GoogleWorkspaceExample'
    New-Item -ItemType Directory -Force $keyDirectory | Out-Null
    $keyPath = Join-Path $keyDirectory 'mock-service-account.json'
    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        @{ type = 'service_account'; client_email = 'example@mock-project.iam.gserviceaccount.com'; private_key = $rsa.ExportPkcs8PrivateKeyPem() } |
            ConvertTo-Json | Set-Content -Path $keyPath -Encoding utf8
    }
    finally { $rsa.Dispose() }
    $base = $MockUrl.TrimEnd('/')
    $env:ConnectionStrings__GoogleSheets = "Provider=GoogleSheets;SpreadsheetId=mock-spreadsheet-0001;Sheets=Projects:101:ProjectId,Requests:102:OperationId;" +
        "ServiceAccountKeyFile=$keyPath;AllowWrite=true;ApiUrl=$base/;TokenUrl=$base/token"
    Write-Host "モック ($base) につなぎます。先にモックを起動しておいてください: dotnet run --project Source/GoogleWorkspace.Mock"
}
elseif (Test-Path $settingsPath) {
    $connectionStrings = (Get-Content -Raw $settingsPath | ConvertFrom-Json -AsHashtable).ConnectionStrings
    $connectionString = if ($connectionStrings) { [string]$connectionStrings.GoogleSheets } else { '' }
    if (-not $connectionString) { throw "デザイナの設定に ConnectionStrings:GoogleSheets がありません: $settingsPath" }
    $env:ConnectionStrings__GoogleSheets = $connectionString
}
elseif (-not $env:ConnectionStrings__GoogleSheets) {
    throw "デザイナの設定が無く、環境変数 ConnectionStrings__GoogleSheets もありません (モックで試すときは -Mock): $settingsPath"
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
$appUrl = "http://localhost:$Port"
$env:ASPNETCORE_URLS = $appUrl

Write-Host "アプリ: $appUrl/  (admin / admin でログイン)"
$serverProject = Join-Path $exampleDirectory 'LowCodeApp.Server'
$stampPath = Join-Path $serverProject 'obj/demo-build-commit.txt'
$commit = (& git -C $exampleDirectory rev-parse HEAD 2>$null)
if ($LASTEXITCODE -ne 0) { $commit = '' }
$builtCommit = if (Test-Path $stampPath) { (Get-Content -Raw $stampPath).Trim() } else { '' }
if ($Rebuild -or ($commit -and $commit -ne $builtCommit)) {
    Write-Host 'ビルドし直します (リポジトリを取り直した後の最初の起動・数分かかります)。'
    #ノードを 1 つにする (差分なしのビルドを並列で行うと、MSBuild のノードが落ちるマシンがある)
    & dotnet build $serverProject --no-incremental -m:1 -v quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。前に起動したアプリが動いていれば、止めてからもう一度実行してください。' }
    if ($commit) { Set-Content -Path $stampPath -Value $commit -NoNewline }
}

& dotnet run --project $serverProject --no-launch-profile
exit $LASTEXITCODE
