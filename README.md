# Windows 端末キッティング方式 調査結果ビューアー

`windows-kitting-spec-sheets` の調査結果（技術仕様書 25 章／パラメータ 477 件／出典 51 件）を、
Windows Forms アプリで読み・探し・確認し、最新仕様を取り直して更新できるようにしたものです。

- 原本（`research-data.json`）は読み取り専用です。アプリから書き換えることはできません。
- 利用者が入れるものは、この端末の `%APPDATA%\KittingViewer\` に持ちます。

| ファイル | 中身 |
|---|---|
| `review.json` | ⑥確認状況（状況・メモ・確認者） |
| `revisions.json` | ⑦で書き換えた値と、反映した出典の文書更新日 |
| `fetch-state.json` | ⑦の取込結果（HTTP・ページの更新日・本文ハッシュ） |
| `pages\<出典ID>.txt` | ⑦で取り込んだページ本文（照合と抜粋に使う） |

## 起動

```cmd
start.cmd
```

`.NET 10 SDK` があれば、ビルドしてそのまま起動します。実行ファイルだけを使う場合は次のとおりです。

```cmd
dotnet build KittingViewer.slnx -c Release
src\KittingViewer.App\bin\Release\net10.0-windows\KittingViewer.App.exe
```

別の調査結果データを読ませたいときは、JSON のパスを引数に渡します。

```cmd
KittingViewer.App.exe D:\work\research-data.json
```

## 画面

| タブ | できること |
|---|---|
| ① 技術仕様書 | 左の目次（25 章＋節）から選び、右に本文を表示。見出し・段落・箇条書き・表・注意枠を HTML 版と同じ体裁で描く。目次と本文をキーワードで絞り込み、該当語を黄色く塗る。表と段落は選択してコピーできる |
| ② パラメータ一覧 | 477 件を区分・フラグ（未確認／非サポート／変更不可）・確認状況・キーワードで絞り込み。列見出しクリックで並べ替え。選んだ 1 件の詳細と出典を下に表示し、確認状況・メモ・確認者をその場で記録できる。CSV 出力あり |
| ③ 出典一覧 | Microsoft Learn 51 件の書誌情報と URL。選んだ出典を根拠にしているパラメータを一覧表示（ダブルクリックで②へ移動）。URL はブラウザーで開ける |
| ④ 横断検索 | 技術仕様書・パラメータ・出典をまとめて検索。結果をダブルクリックすると該当タブの該当位置へ飛び、本文なら該当語を塗る。結果の CSV 出力あり |
| ⑤ サマリ | 区分別の件数、区分見出しと実データの照合、フラグ別の件数、確認状況の内訳、よく使った出典（被参照 上位 12 件）、文書情報と章ごとの分量 |
| ⑥ 確認状況 | 要確認 30 件の片付き具合。状況ごとの内訳と、入力済みの記録の一覧。CSV 出力あり |
| ⑦ 最新仕様の取込 | 出典 51 件の URL を Microsoft Learn から取り直し、①ページの更新日が記録と違うか、②記録している値が本文にまだ載っているかを判定。値の書き換え（原本は残したまま）と、出典の文書更新日の反映ができる。CSV 出力あり（画面の絞り込みをそのまま書き出す） |

### ⑦ 最新仕様の取込

「Microsoft Learn から取り込む」を押すと、出典 51 件を順に取り直します（同時 4 本・User-Agent 明示・失敗は 1 回だけ再試行）。
取得したページ本文は端末に保存し、以降は通信せずに照合と抜粋ができます。

**出典の判定**

| 判定 | 意味 |
|---|---|
| 変更なし | ページの `ms.date`／`updated_at` が記録と同じ |
| ページ更新あり | 記録した時点から Learn 側の記載が変わっている |
| 更新日を反映済 | 上を確認して、出典一覧の文書更新日を取得値へ書き換えた |
| 取得失敗 | HTTP エラーや本文が取れなかった |
| 未取込 | まだ取りに行っていない |

**値の判定**（記録している値から数値・英字の語を取り出し、本文に残っているかを見る）

| 判定 | 意味 |
|---|---|
| 一致 | 照合語がすべて本文にある |
| 一部一致 | 一部だけある。人の目で見る |
| 見当たらない | どれも無い。人の目で見る |
| 照合不能 | 日本語だけの値など、機械では照合できない（1 桁の数字は照合語にしない） |

書き方が違うだけの不一致を拾わないよう、照合語を作るときに次の 3 つを吸収します。

| 吸収するもの | 例 |
|---|---|
| 日付 | `2026-01-06` ↔ `January 6, 2026`／`2024-05` ↔ `May 2024`／`2023年4月11日` ↔ `April 11, 2023` |
| 略語 | `ConfigMgr` ↔ `Configuration Manager`、`HKLM` ↔ `HKEY_LOCAL_MACHINE`、`WinPE` ↔ `Windows PE`、`ESP` ↔ `Enrollment Status Page`、`GCC High` ↔ `GCCH` など |
| ハイフン | `Long-Term Servicing Channel` ↔ `long term servicing channel`、`Wi-Fi` ↔ `Wi Fi`（日付や数値のハイフンは緩めない） |
| 概数 | 「18 エクサバイト（約 1,880 万テラバイト）」の括弧内は照合しない（本文は `~18.8 million terabytes` と書く） |

判定は「ここを見たほうがよい」を挙げるところまでで、**値は自動で書き換えません**。
書き換えるときは⑦の右側で新しい値・理由を入れて「更新を保存」を押します。
原本は残るので、②では「更新後の値（原本: …）」の形で両方が見え、「原本に戻す」でいつでも戻せます。

## フォルダー構成

```
kitting-research-viewer/
  KittingViewer.slnx
  start.cmd                     起動用
  build/
    build_data.py               HTML 3 冊 → research-data.json の生成
    screenshots/                UiSmoke（模擬）が残した画面と実行レポート
    live-screenshots/           UiSmoke --live（実通信）が残した画面と実行レポート
  docs/
    設計書.md
  src/
    KittingViewer.Core/         読み込み・検索・絞り込み・確認状況・取込・照合・更新・書き出し・集計
    KittingViewer.App/          画面（WinForms）と Data/research-data.json
  tests/
    KittingViewer.Tests/        xUnit 103 件（通信しない）
  tools/
    KittingViewer.UiSmoke/      画面を実際に開いて操作しスクリーンショットを残す確認ツール
```

## データの作り直し

調査結果の HTML を直したら、次で JSON を作り直します（既定の読み元は `..\windows-kitting-spec-sheets`）。

```cmd
python build\build_data.py
```

出力は `src\KittingViewer.App\Data\research-data.json`（約 490 KB）です。生成時に
「パラメータの出典 ID がすべて出典一覧にあるか」を確認し、未解決があれば標準出力に出します。

## 確認（テスト）

```cmd
dotnet test tests\KittingViewer.Tests\KittingViewer.Tests.csproj
tools\KittingViewer.UiSmoke\bin\Debug\net10.0-windows\KittingViewer.UiSmoke.exe build\screenshots
tools\KittingViewer.UiSmoke\bin\Debug\net10.0-windows\KittingViewer.UiSmoke.exe build\live-screenshots --live
```

- `dotnet test` … 103 件。データの整合（章 25／パラメータ 477／出典 51、出典 ID がすべて解決すること、
  区分見出しの件数と実データの一致）、検索・絞り込み、確認状況の保存、CSV 書き出し、
  ⑦の HTML 解析・値の照合・取込結果と更新の保存を確かめます。ここでは通信しません。
- `UiSmoke` … 実データで主画面を開き、全 25 章の描画、区分やフラグでの絞り込み、確認状況の記録、
  横断検索からの移動、⑦の取込と値の更新までを操作して 20 項目を判定し、PNG 19 枚とレポートを残します。
  既定では⑦の取込を通信せずに模擬します（判定の出し分けを確かめるため、ページ更新あり 2 件・取得失敗 1 件などをわざと作ります）。
- `UiSmoke --live` … ⑦の取込だけを実際の Microsoft Learn に対して行います。
- 確認状況・更新・取込結果はすべて出力フォルダー配下の一時ファイル（`review-smoke.json`／`refresh-smoke\`）に書くので、
  利用者の記録には触りません。

## 元の調査結果

`..\windows-kitting-spec-sheets`

- `index.html` / `01_technical_spec.html` / `02_parameter_sheet.html` / `03_source_list.html`
- `01_技術仕様書_Windows端末キッティング方式.docx`（A4 縦 84 頁）
- `02_パラメータシート_Windows端末キッティング方式.xlsx`（5 シート）

出典はすべて Microsoft Learn、参照日は 2026-09-19 です。値は変わりうるので、
⑦最新仕様の取込で Learn 側の更新を確かめてから設計に採用してください。
⑦で書き換えた値は原本に戻らないので、原本を更新したいときは HTML を直して JSON を作り直します。
