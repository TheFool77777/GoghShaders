# GoghShaders

> 讓 gogh 的天空、海和燈光更漂亮。
> 還多了「下雪」和「煙火」兩種天氣。

[![Latest Release](https://img.shields.io/github/v/release/TheFool77777/GoghShaders?display_name=tag&style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TheFool77777/GoghShaders/total?style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases)
[![License](https://img.shields.io/badge/license-MIT-6f42c1?style=flat-square)](LICENSE)

**[立即下載 ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)　·　[查看完整下載頁](https://github.com/TheFool77777/GoghShaders/releases/latest)**

![GoghShaders 使用畫面](docs/cover.png)

上圖就是這個模組的效果：新的天空、海和燈光。

[繁體中文](README.md) · [简体中文](README.zh-CN.md) · [English](README.en.md) · [日本語](README.ja.md)

## 這是什麼？

GoghShaders 是一個讓 gogh 畫面更漂亮的光影模組。

安裝很簡單：裝好 MelonLoader，把 `GoghShaders.dll` 丟進 `Mods`，再開啟遊戲。

> **建議和 [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) 一起裝。** gogh 本來就會卡，開了光影會更卡，GoghOptimizer 可以讓遊戲順一點。
>
> **目前是測試版。** 每台電腦的環境不同，遊戲官方改版後也可能暫時不相容。如果遇到異常，關閉遊戲，把 `Mods` 裡的 `GoghShaders.dll` 刪掉就會恢復原樣。

## 功能

### 新的海

有海的房間，海面會換成會反光、有波浪的新海，燈籠的光也會倒映在海上。

![海的前後對比](docs/compare-sea.png)

### 新的天空

看得到天空的房間會換成新的天空：立體的雲、太陽和月亮、星星和銀河。顏色會跟著房間的時間變化，白天、黃昏、晚上都不一樣。

![新的天空](docs/sky.png)

### 燈光

- 燈具、燈籠、蠟燭、螢幕會發光，照亮周圍。
- 下雨時地面會變濕，屋簷下不會淋到雨。
- 角色的打光維持遊戲原本的樣子。

![燈光](docs/lights.png)

### 兩種新天氣：下雪、煙火

遊戲原本的天氣選單裡會多出「下雪」和「煙火」兩個按鈕。

![天氣選單](docs/weather-menu.png)

- **下雪：** 天空飄雪，地面、屋頂、桌面和樹葉上慢慢積起白雪。
- **煙火：** 海面上空施放煙火，海和雲都會被照亮。

![下雪](docs/snow.png)

![煙火](docs/fireworks.png)

新天氣只有你自己看得到，不會影響其他玩家。

## 操作

- **F6：** 開關模組，可以快速比較開和關的差別。
- **選單裡的「光影」：** 在天氣選單的「上帝光」下面，和 F6 是同一個開關。
- **F5：** 打開調整面板，可以調整亮度、霧、雲量等效果。

## 安裝方式

### 第 1 步：安裝 MelonLoader

1. 開啟 [MelonLoader Installer 官方下載頁](https://github.com/LavaGang/MelonLoader.Installer/releases)。
2. 下載安裝器並開啟。
3. 在安裝器裡選擇 gogh 的 `gogh.exe`。
4. 版本選 **MelonLoader 0.7.3**，按下 **Install**。

### 第 2 步：啟動一次遊戲

從 Steam 開啟 gogh，看到遊戲主畫面後關閉遊戲。

這一步會自動建立 `Mods` 資料夾。

### 第 3 步：放入 DLL

1. 到 [GoghShaders Releases](https://github.com/TheFool77777/GoghShaders/releases/latest) 下載 `GoghShaders.zip`。
2. 解壓縮 ZIP。
3. 把裡面的 `GoghShaders.dll` 放進 gogh 資料夾的 `Mods`。
4. 再次開啟遊戲，完成。

遊戲資料夾通常可以從 Steam 找到：

**收藏庫 → 右鍵 gogh → 管理 → 瀏覽本機檔案**

放好之後，檔案位置會是：

```text
gogh 資料夾\Mods\GoghShaders.dll
```

## 下載

- [下載最新 ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)
- [下載 DLL](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.dll)
- [MelonLoader Installer 官方下載](https://github.com/LavaGang/MelonLoader.Installer/releases)

## 確認成功

進入房間後按 **F6**，畫面在新舊光影之間切換，就代表成功。

也可以在 `MelonLoader\Logs` 裡搜尋：

```text
GoghShaders 1.0.0 ready
```

## 已知問題

- 部分房間的海還不支援，會維持遊戲原本的樣子。
- 煙火只在晚上和黃昏看得到，白天不會出現。
- 屋簷下不會下雨、下雪。
- 如果遊戲正在下雨時切到下雪或煙火，遊戲的天氣會切成晴天，其他玩家看到的也會是晴天。
- 天氣和 F5 面板的調整，重開遊戲後會回到預設。
- 光影效果會多用一些顯示卡效能。覺得卡的話，可以在 F5 面板關掉部分效果。

## 常見問題

### 找不到 Mods 資料夾

先用 MelonLoader 開啟一次遊戲，看到主畫面後關閉，`Mods` 就會出現。

### 可以和其他模組一起用嗎？

可以，已和 GoghOptimizer 等模組一起測試。

## 移除

關閉遊戲，刪除這個檔案即可：

```text
Mods\GoghShaders.dll
```

## 其他模組

其他 gogh 模組，安裝方式都一樣，把 DLL 放進同一個 `Mods` 資料夾就能一起使用：

| 模組 | 內容 | 下載 |
|---|---|---|
| [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) | 讓遊戲更順、更省資源，幀數更高、進房間更快，還修了幾個官方小問題 | [ZIP](https://github.com/TheFool77777/GoghOptimizer/releases/latest/download/GoghOptimizer.zip) |
| [GoghUnlimitedText](https://github.com/TheFool77777/GoghUnlimitedText) | 解除聊天、個人資料、任務的字數限制，想打多少就打多少 | [ZIP](https://github.com/TheFool77777/GoghUnlimitedText/releases/latest/download/GoghUnlimitedText.zip) |
| [freecam](https://github.com/TheFool77777/freecam) | 突破房間的鏡頭邊界，單人房與多人房都能自由拉遠、移動視角 | [ZIP](https://github.com/TheFool77777/freecam/releases/latest/download/freecam.zip) |
| [GoghPetChat](https://github.com/TheFool77777/GoghPetChat) | 桌寵模式頭上顯示自己和室友的任務，點一下就能直接修改 | [ZIP](https://github.com/TheFool77777/GoghPetChat/releases/latest/download/GoghPetChat.zip) |

## 作者

**yakou**

## 授權

[MIT License](LICENSE)
