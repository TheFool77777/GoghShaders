# GoghShaders

> gogh の空・海・ライティングをもっときれいに。
> さらに「雪」と「花火」の 2 つの天気を追加します。

[![Latest Release](https://img.shields.io/github/v/release/TheFool77777/GoghShaders?display_name=tag&style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TheFool77777/GoghShaders/total?style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases)
[![License](https://img.shields.io/badge/license-MIT-6f42c1?style=flat-square)](LICENSE)

**[ZIP をダウンロード](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)　·　[ダウンロードページ](https://github.com/TheFool77777/GoghShaders/releases/latest)**

![GoghShaders の画面](docs/cover.png)

これがこの Mod の効果です。新しい空、海、ライティング。

[繁體中文](README.md) · [简体中文](README.zh-CN.md) · [English](README.en.md) · [日本語](README.ja.md)

## これは何？

GoghShaders は、gogh の見た目をきれいにする光と影の Mod です。

導入は簡単です。MelonLoader を入れて、`GoghShaders.dll` を `Mods` に入れ、ゲームを起動するだけです。

> **[GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) と一緒に入れるのがおすすめです。** gogh はもともと重くなりやすく、この Mod を入れるとさらに重くなります。GoghOptimizer を入れると動作が軽くなります。
>
> **現在はテスト版です。** PC の環境はそれぞれ異なり、ゲームの公式アップデートで一時的に対応しなくなることもあります。おかしいと感じたら、ゲームを閉じて `Mods` の `GoghShaders.dll` を削除すれば元に戻ります。

## 機能

### 新しい海

海のあるルームでは、光を反射して波打つ新しい海に変わり、ランタンの光も水面に映ります。

![海のビフォーアフター](docs/compare-sea.png)

### 新しい空

空が見えるルームでは、立体的な雲、太陽と月、星と天の川のある新しい空に変わります。色はルームの時間帯に合わせて変わり、昼・夕方・夜でそれぞれ違って見えます。

![新しい空](docs/sky.png)

### ライティング

- ランプ、ランタン、ろうそく、モニターが光り、まわりを照らします。
- 雨の日は地面が濡れます。屋根の下は濡れません。
- アバターのライティングはゲーム本来のままです。

![ライティング](docs/lights.png)

### 2 つの新しい天気：雪と花火

ゲームの天気メニューに「雪」と「花火」のボタンが増えます。

![天気メニュー](docs/weather-menu.png)

- **雪：** 雪が舞い、地面・屋根・テーブル・葉っぱが少しずつ白くなります。
- **花火：** 海の上空に花火が上がり、海と雲を照らします。

![雪](docs/snow.png)

![花火](docs/fireworks.png)

新しい天気は自分にだけ見え、ほかのプレイヤーには影響しません。

## 操作

- **F6：** Mod のオン・オフ。違いを見比べるのに便利です。
- **天気メニューの「光影」：** ゴッドレイ（上帝光）のすぐ下にあり、F6 と同じスイッチです。
- **F5：** 調整パネルを開き、明るさ・霧・雲の量などを調整できます。

## 導入方法

### 手順 1：MelonLoader をインストール

1. [MelonLoader Installer 公式ダウンロードページ](https://github.com/LavaGang/MelonLoader.Installer/releases) を開きます。
2. インストーラーをダウンロードして起動します。
3. インストーラーで gogh の `gogh.exe` を選びます。
4. バージョンは **MelonLoader 0.7.3** を選び、**Install** を押します。

### 手順 2：ゲームを一度起動

Steam から gogh を起動し、メイン画面が出たらゲームを閉じます。

これで `Mods` フォルダが作られます。

### 手順 3：DLL を入れる

1. [GoghShaders Releases](https://github.com/TheFool77777/GoghShaders/releases/latest) から `GoghShaders.zip` をダウンロードします。
2. ZIP を展開します。
3. 中の `GoghShaders.dll` を gogh フォルダの `Mods` に入れます。
4. もう一度ゲームを起動すれば完了です。

ゲームフォルダは Steam から開けます：

**ライブラリ → gogh を右クリック → 管理 → ローカルファイルを閲覧**

配置後のファイルの場所：

```text
gogh フォルダ\Mods\GoghShaders.dll
```

## ダウンロード

- [最新の ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)
- [DLL のみ](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.dll)
- [MelonLoader Installer 公式](https://github.com/LavaGang/MelonLoader.Installer/releases)

## 動作確認

ルームに入って **F6** を押し、新しい見た目と元の見た目が切り替われば成功です。

`MelonLoader\Logs` で次の文字列を検索しても確認できます：

```text
GoghShaders 1.0.0 ready
```

## 既知の問題

- 一部のルームの海はまだ対応しておらず、ゲーム本来の見た目のままです。
- 花火は夜と夕方だけで、昼は見えません。
- 屋根の下では雨も雪も降りません。
- ゲームが雨のときに雪や花火に切り替えると、ゲームの天気が晴れになり、ほかのプレイヤーにも晴れに見えます。
- 天気と F5 パネルの設定は、ゲームを再起動すると元に戻ります。
- 効果のぶん、グラフィックの負荷が少し増えます。重いと感じたら、F5 パネルで一部の効果をオフにしてください。

## よくある質問

### Mods フォルダが見つからない

MelonLoader を入れた状態でゲームを一度起動し、メイン画面が出たら閉じてください。`Mods` が作られます。

### ほかの Mod と一緒に使える？

使えます。GoghOptimizer などと一緒に動作確認しています。

## 削除

ゲームを閉じて、次のファイルを削除するだけです：

```text
Mods\GoghShaders.dll
```

## ほかの Mod

ほかの gogh 向け Mod です。導入方法はどれも同じで、同じ `Mods` フォルダに DLL を入れれば一緒に使えます：

| Mod | 内容 | ダウンロード |
|---|---|---|
| [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) | ゲームを軽く、なめらかに。フレームレートアップ、読み込み高速化、公式の小さな不具合も修正します | [ZIP](https://github.com/TheFool77777/GoghOptimizer/releases/latest/download/GoghOptimizer.zip) |
| [GoghUnlimitedText](https://github.com/TheFool77777/GoghUnlimitedText) | チャット・プロフィール・ミッションの文字数制限をなくします | [ZIP](https://github.com/TheFool77777/GoghUnlimitedText/releases/latest/download/GoghUnlimitedText.zip) |
| [freecam](https://github.com/TheFool77777/freecam) | ルームのカメラ範囲の制限をなくし、ソロでもマルチでも自由に引いたり動かしたりできます | [ZIP](https://github.com/TheFool77777/freecam/releases/latest/download/freecam.zip) |
| [GoghPetChat](https://github.com/TheFool77777/GoghPetChat) | デスクトップマスコットで自分とルームメイトのミッションを頭の上に表示、クリックで編集できます | [ZIP](https://github.com/TheFool77777/GoghPetChat/releases/latest/download/GoghPetChat.zip) |

## 作者

**yakou**

## ライセンス

[MIT License](LICENSE)
