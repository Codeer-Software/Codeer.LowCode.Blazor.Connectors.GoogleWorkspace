#Requires -Version 7.0

<#
.SYNOPSIS
    サンプルアプリ (Source/Example) を起動する。

.DESCRIPTION
    Google スプレッドシートの接続文字列は環境変数 ConnectionStrings__GoogleSheets でアプリに渡す (appsettings には書かない)。
    -Mock のときは、モック (Source/GoogleWorkspace.Mock。先に起動しておく) につなぐ接続文字列を作る (サービス アカウントの鍵はその場で作る使い捨て)。
    -Mock でなければ、デザイナの設定 (Design/designer.settings.Development.json) の ConnectionStrings:GoogleSheets を使い、
    無ければ (ファイルが無い・ファイルにその項目が無い)、既にある環境変数を使う。
    どちらを使ったかを 1 行表示する (接続文字列は表示しない)。

    メンションの通知を Google Chat に送るとき (Docs/Example.md の「メンションの通知を Google Chat に送る」) は、Chat アプリのサービス アカウントの鍵を、
    環境変数 GoogleChat__ServiceAccountKeyFile (か GoogleChat__ServiceAccountEmail と GoogleChat__PrivateKey) で渡す。鍵が無ければ、通知は送らない (ほかは動く)。
    -Mock のときは、モックの Chat API へ送る設定を作る (投稿はモックの /mock/messages で見る)。

    先に Docs/Example.md の手順 (DB・デプロイ) を済ませておく。止めるときは Ctrl+C。

    リポジトリを取り直した後の最初の起動では、差分なしでビルドし直す (前のビルドの中間ファイルが残ったまま差分ビルドをすると、
    ブラウザが読む .wasm が 404 になることがあるため)。ビルドしたコミットを LowCodeApp.Server/obj に覚えておき、変わっていたらビルドし直す。
    git が無い・リポジトリでない (ZIP で取った) ときは、コミットを見比べない (ビルドし直すのは -Rebuild のときだけ)。

.PARAMETER Port
    アプリのポート (既定 5085)。

.PARAMETER Mock
    モックにつなぐ (Google のアカウントなしで試す)。

.PARAMETER MockUrl
    -Mock のときのモックの URL (既定 http://localhost:5091。モックの既定のポート)。

.PARAMETER Https
    https://localhost:<HttpsPort> で起動する。Google Chat の投稿のリンク (https だけ) から、このアプリの画面を開けるようにするときに使う。
    リンクのひな型 (GoogleChatMention:LinkFormat) と、リンクに使ってよいオリジン (GoogleChat:AllowedLinkOrigins) も、その URL に合わせる。
    開発用の証明書が信頼されていること (dotnet dev-certs https --trust) が要る。

.PARAMETER HttpsPort
    -Https のときのポート (既定 7137。appsettings.json のリンクのひな型と同じ)。

.PARAMETER Rebuild
    差分なしでビルドし直してから起動する (画面が真っ白・.wasm が 404 のとき)。
#>
[CmdletBinding()]
param(
    [int] $Port = 5085,
    [switch] $Mock,
    [string] $MockUrl = 'http://localhost:5091',
    [switch] $Https,
    [int] $HttpsPort = 7137,
    [switch] $Rebuild
)

Set-StrictMode -Version 3.0
$ErrorActionPreference = 'Stop'
#外のコマンド (git・dotnet) の終了コードは、自分で見る (利用者の設定で、0 でない終了コードが例外になる PowerShell でも、同じに動く)
$PSNativeCommandUseErrorActionPreference = $false

$exampleDirectory = Split-Path -Parent $PSScriptRoot
$settingsPath = Join-Path $exampleDirectory 'Design/designer.settings.Development.json'

#前に -Mock で起動した PowerShell で続けて実物につなぐときに、モック用の接続文字列と Chat の設定を残さない。
#接続文字列と Chat の鍵は、モック用の値のままのときだけ消す (その後に自分で入れた値は残す)。Chat の URL は、-Mock だけが入れるので、いつも消す
$mockKeyPath = Join-Path (Join-Path ([System.IO.Path]::GetTempPath()) 'GoogleWorkspaceExample') 'mock-service-account.json'
if ($env:GoogleWorkspaceExample__ChatMock) {
    if ("$env:ConnectionStrings__GoogleSheets".Contains("ServiceAccountKeyFile=$mockKeyPath;")) { Remove-Item Env:ConnectionStrings__GoogleSheets -ErrorAction Ignore }
    if ($env:GoogleChat__ServiceAccountKeyFile -eq $mockKeyPath) { Remove-Item Env:GoogleChat__ServiceAccountKeyFile -ErrorAction Ignore }
    Remove-Item Env:GoogleChat__ApiUrl, Env:GoogleChat__TokenUrl, Env:GoogleWorkspaceExample__ChatMock -ErrorAction Ignore
}

if ($Mock) {
    #モックは鍵の形だけを見る (署名は確かめない)。使い捨ての鍵を一時フォルダに作る
    $keyPath = $mockKeyPath
    New-Item -ItemType Directory -Force (Split-Path -Parent $keyPath) | Out-Null
    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        @{ type = 'service_account'; client_email = 'example@mock-project.iam.gserviceaccount.com'; private_key = $rsa.ExportPkcs8PrivateKeyPem() } |
            ConvertTo-Json | Set-Content -Path $keyPath -Encoding utf8
    }
    finally { $rsa.Dispose() }
    $base = $MockUrl.TrimEnd('/')
    $env:ConnectionStrings__GoogleSheets = "Provider=GoogleSheets;SpreadsheetId=mock-spreadsheet-0001;Sheets=Projects:101:ProjectId,Requests:102:OperationId,Notes:103:NoteId;" +
        "ServiceAccountKeyFile=$keyPath;AllowWrite=true;ApiUrl=$base/;TokenUrl=$base/token"
    #メンションの通知も、モックの Chat API へ送る (同じ使い捨ての鍵)
    $env:GoogleChat__ServiceAccountKeyFile = $keyPath
    $env:GoogleChat__ApiUrl = "$base/"
    $env:GoogleChat__TokenUrl = "$base/token"
    $env:GoogleWorkspaceExample__ChatMock = '1'
    Write-Host "モック ($base) につなぎます。先にモックを起動しておいてください: dotnet run --project Source/GoogleWorkspace.Mock"
}
else {
    #デザイナの設定に接続文字列があれば、それを使う。無ければ (ファイルが無い・その項目が無い)、既にある環境変数を使う
    $connectionString = ''
    if (Test-Path $settingsPath) {
        #項目は添字で引く (無い項目を .名前 で引くと、Set-StrictMode ではエラーになる)
        $settings = Get-Content -Raw $settingsPath | ConvertFrom-Json -AsHashtable
        $connectionStrings = if ($settings -is [System.Collections.IDictionary]) { $settings['ConnectionStrings'] } else { $null }
        if ($connectionStrings -is [System.Collections.IDictionary]) { $connectionString = [string]$connectionStrings['GoogleSheets'] }
    }
    if ($connectionString) {
        $env:ConnectionStrings__GoogleSheets = $connectionString
        Write-Host '接続文字列: デザイナの設定 (ConnectionStrings:GoogleSheets) を使います。'
    }
    elseif ($env:ConnectionStrings__GoogleSheets) {
        #同じ PowerShell の中で前に入れた値も、ここで使われる
        Write-Host '接続文字列: デザイナの設定に無いので、既にある環境変数 ConnectionStrings__GoogleSheets を使います。'
    }
    else {
        throw "デザイナの設定に ConnectionStrings:GoogleSheets が無く、環境変数 ConnectionStrings__GoogleSheets もありません (モックで試すときは -Mock): $settingsPath"
    }
}

$env:ASPNETCORE_ENVIRONMENT = 'Development'
if ($Https) {
    & dotnet dev-certs https --check --trust | Out-Null
    if ($LASTEXITCODE -ne 0) { throw '開発用の HTTPS の証明書が信頼されていません。dotnet dev-certs https --trust を実行してから、やり直してください。' }
    $appUrl = "https://localhost:$HttpsPort"
    #Google Chat の投稿のリンクを、この URL のアプリの画面にする
    $env:GoogleChat__AllowedLinkOrigins__0 = $appUrl
    $env:GoogleChatMention__LinkFormat = "$appUrl/Main/{ModuleName}/{RecordId}"
}
else {
    $appUrl = "http://localhost:$Port"
}
$env:ASPNETCORE_URLS = $appUrl

Write-Host "アプリ: $appUrl/  (admin / admin でログイン)"
$chatNotice = if ($Mock) { "送る (モックへ。投稿は $($MockUrl.TrimEnd('/'))/mock/messages で見る)" }
    elseif ($env:GoogleChat__ServiceAccountKeyFile -or $env:GoogleChat__ServiceAccountEmail) { '送る (環境変数 GoogleChat__* の設定を使う)' }
    else { '送らない (環境変数 GoogleChat__ServiceAccountKeyFile が無い)' }
Write-Host "メンションの通知 (Google Chat): $chatNotice"
$serverProject = Join-Path $exampleDirectory 'LowCodeApp.Server'
$stampPath = Join-Path $serverProject 'obj/demo-build-commit.txt'
#git が無い・リポジトリでない (ZIP で取った) ときは、コミットを見比べない (ビルドし直すのは -Rebuild のときだけ)
$commit = ''
if (Get-Command git -ErrorAction Ignore) {
    #PowerShell 7.0・7.1 は、外のコマンドが標準エラーに書くと (リポジトリでないとき)、例外にする。それも、見比べない扱いにする
    try {
        $commit = [string](& git -C $exampleDirectory rev-parse HEAD 2>$null)
        if ($LASTEXITCODE -ne 0) { $commit = '' }
    }
    catch { $commit = '' }
}
#空のファイル (書いている途中で止まった) は、Get-Content が何も返さない (メソッドを呼ぶとエラーになるので、文字に埋めてから整える)
$builtCommit = if (Test-Path $stampPath) { "$(Get-Content -Raw $stampPath)".Trim() } else { '' }
if ($Rebuild -or ($commit -and $commit -ne $builtCommit)) {
    Write-Host 'ビルドし直します (リポジトリを取り直した後の最初の起動・数分かかります)。'
    #ノードを 1 つにする (差分なしのビルドを並列で行うと、MSBuild のノードが落ちるマシンがある)
    & dotnet build $serverProject --no-incremental -m:1 -v quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw 'ビルドに失敗しました。前に起動したアプリが動いていれば、止めてからもう一度実行してください。' }
    if ($commit) { Set-Content -Path $stampPath -Value $commit -NoNewline }
}

& dotnet run --project $serverProject --no-launch-profile
exit $LASTEXITCODE
