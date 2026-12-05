# MiniTimer

[English](README.md) | 日本語

画面の隅に小さなタイマーを複数並べて表示する、Windows向けの常駐タイマー。カウントダウン、カウントアップ、湧き幅（最小〜最大）、時刻まで（22:30までなど）の4モードを持ち、グローバルホットキーで操作できる。

## 機能

- タイマーごとに独立した小窓を表示し、位置、サイズ、配色、透明度を個別に設定
- 4つの計測モード
  - カウントダウン: 指定時間から0まで
  - カウントアップ: 0から経過時間を表示し、指定時間で通知
  - 湧き幅: 最小時間で通知し、最大時間まで残りを表示
  - 時刻まで: 22:30のような時刻までの残りを表示し、その時刻に通知。自動リピートでは翌日の同じ時刻まで数える
- 事前通知と自動リピート
- 通知方法として点滅、サウンド（任意の音声ファイルを指定可）、Windows通知を選択
- グローバルホットキーで開始、リセット、全窓のロック切替（既定は`Ctrl+Alt+L`）
- ロック中の窓はクリックを透過し、ゲームや作業画面の上に重ねて表示
- タスクトレイから管理パネルの表示、各窓の表示切替、ロック解除
- 計測中に終了しても、再起動後に経過時間を引き継ぐ
- Windows起動時の自動起動
- 英語と日本語のUI

## 表示言語

UIの既定は英語。日本語にするには、管理パネル下部の「English ▾」を押して「日本語」を選ぶ。開いている窓にはすぐ反映し、選択は設定ファイルに保存する。保存済みのタイマー名は変えない。

## 動作環境

- Windows 10 / 11（x64）

## ダウンロード

[最新リリース](https://github.com/suzutan/MiniTimer/releases/latest)から`MiniTimer.exe`をダウンロードして実行する。.NETランタイムは不要。ファイルの確認用に`MiniTimer.exe.sha256`も添付している。

## ビルド

.NET 11 SDKが必要。

```powershell
dotnet test MiniTimer.slnx
```

.NETランタイムなしで動く単一exeを作るには`publish.ps1`を実行する。`dist\MiniTimer.exe`が出力される。`-Version 1.2.3`でexeのバージョンを指定できる。

```powershell
./publish.ps1
```

Microsoft Store向けのMSIXパッケージを作るには、リリースのバージョンを指定して`publish-msix.ps1`を実行する。Windows SDKが必要で、`dist\MiniTimer.msix`が出力される。Storeが署名するため、パッケージは署名しない。CIはworkflow artifactの`MiniTimer-msix`としてアップロードする。

```powershell
./publish-msix.ps1 -Version 1.2.3
```

## リリース

`main`へのpushでCIが通り、リリース対象のコミットが含まれていれば自動でリリースする。バージョンはSemVerで、前回のタグ以降の[Conventional Commits](https://www.conventionalcommits.org/ja/)のprefixから決める。

| コミット | バージョンの変化 |
| --- | --- |
| `feat!:`または`BREAKING CHANGE:`フッター | major |
| `feat:` | minor |
| `fix:`または`perf:` | patch |
| `chore:`、`docs:`、`ci:`などその他のprefix | リリースしない |

PRはsquash mergeするため、PRタイトルが判定対象のコミットになる。

## 設定ファイル

設定は`MiniTimer.settings.json`に保存する。保存先はexeと同じフォルダで、書き込めない場合は`%LOCALAPPDATA%\MiniTimer\settings.json`を使う。Microsoft Store版は常に`%LOCALAPPDATA%\MiniTimer\settings.json`を使い、Windowsがパッケージ専用のデータフォルダーに保存する。

## ライセンス

[MIT](LICENSE)
