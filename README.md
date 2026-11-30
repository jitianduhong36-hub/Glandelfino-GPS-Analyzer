# Glandelfino GPS Analyzer

学生フォーミュラ向けのGNSS後処理ソフトと、車両データを共通の時刻で比較するWebビューアーです。

## ダウンロードとセットアップ

[リリース一覧からWindows用セットアップEXEをダウンロード](https://github.com/jitianduhong36-hub/Glandelfino-GPS-Analyzer/releases)

1. `FormulaGNSSSetup-1.0.7.exe` をダウンロードして起動します。
2. インストール画面で保存先を選択します。管理者向けのインストールではWindowsの許可画面が表示されます。
既存版を更新するときは、同じインストール方式（全ユーザー用または現在のユーザー用）を選び、前回のインストール先を使用してください。更新前にFormula PPKとTelemetry Studioを終了してください。方式を変更する場合は旧版が別に残る場合があります。\n\n3. スタートメニューから **Formula PPK** または **Telemetry Studio** を起動します。

Windows x64向けです。セットアップには.NET実行環境とNode.jsが含まれます。セットアップには電子署名がないため、Windowsの警告が表示される場合があります。別のPCでのインストールと実測データを用いた検証はまだ行っていないため、リリースはテスト版です。

## 解析の準備

- SBFをRINEXに変換するにはSeptentrio RxToolsの `sbf2rin.exe`、加速度・姿勢などの抽出には `bin2asc.exe` が必要です。
- PPK解析にはRTKLIBの `rnx2rtkp.exe` が必要です。各ソフトを別途導入し、Formula PPKの「設定」で実行ファイルを指定してください。
- 基準局の観測RINEXと航法RINEXは各自で用意してください。国土地理院からの自動取得は行いません。

## 使い方

Formula PPKでSBF、基準局の観測・航法ファイル、出力先を選び、解析を開始します。出力されたPOS、CSV、KML、センサーCSVを利用できます。KMLの軌跡は線として出力されます。

Telemetry Studioでは「解析フォルダーを開く」から1回分の結果フォルダーを選ぶと、軌跡・速度・姿勢・センサー値を共通タイムラインで表示できます。データはローカルで読み込みます。コース表示はオフライン、地図タイルはインターネットが必要です。

時刻はGPSTです。FIX率は出力された解を分母とする割合で、位置の精度を保証しません。基準局座標や観測範囲、欠測、INS収束状態も確認してください。

## ソースからビルド

Windows、.NET SDK 10、Node.js、Inno Setup 6が必要です。PowerShellで `./Prepare-Installer.ps1` を実行し、`installer/FormulaGNSS.iss` をInno Setupでコンパイルします。Node.jsのライセンス取得にはネットワーク接続が必要です。生成先は `release/` です。

実測ログや個人の位置データ、RxTools、RTKLIBは同梱していません。
