# Glandelfino GPS Analyzer

Windows向けのSBF・PPK解析と、結果を共通時刻で比較するローカルWebビューアーです。

## 必要なもの

- Windows x64、.NET SDK 10（ビルド用）
- Septentrio RxToolsの sbf2rin.exe / bin2asc.exe、RTKLIBの rnx2rtkp.exe（別途導入して設定画面で指定）
- ビューアーにはNode.js 22以上
- 基準局の観測・航法RINEXは利用者が用意します。自動取得はしません。

## ビルドと起動

PowerShellで `./build.ps1` を実行し、`dist/FormulaPpk.exe` を起動します。ビューアーは `vehicle-viewer/Start.cmd` から起動し、解析結果のフォルダーを選択します。データはローカルで処理されます。

インストーラーは `./Prepare-Installer.ps1` で配布用ファイルを作り、Inno Setup 6で `installer/FormulaGNSS.iss` をコンパイルします。Node.jsを同梱する場合はライセンスを確認してください。

結果のFIX率は精度を保証しません。測位品質、基準局座標、時刻、欠測を確認してください。実測サンプルや個人のログは含めていません。既存のKMLは再生成すると線として表示できます。
