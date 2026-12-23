# GoghShaders

> 让 gogh 的天空、海和灯光更漂亮。
> 还多了"下雪"和"烟火"两种天气。

[![Latest Release](https://img.shields.io/github/v/release/TheFool77777/GoghShaders?display_name=tag&style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases/latest)
[![Downloads](https://img.shields.io/github/downloads/TheFool77777/GoghShaders/total?style=flat-square)](https://github.com/TheFool77777/GoghShaders/releases)
[![License](https://img.shields.io/badge/license-MIT-6f42c1?style=flat-square)](LICENSE)

**[立即下载 ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)　·　[查看完整下载页](https://github.com/TheFool77777/GoghShaders/releases/latest)**

![GoghShaders 使用画面](docs/cover.png)

上图就是这个模组的效果：新的天空、海和灯光。

[繁體中文](README.md) · [简体中文](README.zh-CN.md) · [English](README.en.md) · [日本語](README.ja.md)

## 这是什么？

GoghShaders 是一个让 gogh 画面更漂亮的光影模组。

安装很简单：装好 MelonLoader，把 `GoghShaders.dll` 放进 `Mods`，再打开游戏。

> **建议和 [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) 一起装。** gogh 本来就会卡，开了光影会更卡，GoghOptimizer 可以让游戏顺一点。
>
> **目前是测试版。** 每台电脑的环境不同，游戏官方更新后也可能暂时不兼容。如果遇到异常，关闭游戏，把 `Mods` 里的 `GoghShaders.dll` 删掉就会恢复原样。

## 功能

### 新的海

有海的房间，海面会换成会反光、有波浪的新海，灯笼的光也会倒映在海上。

![海的前后对比](docs/compare-sea.png)

### 新的天空

看得到天空的房间会换成新的天空：立体的云、太阳和月亮、星星和银河。颜色会跟着房间的时间变化，白天、黄昏、晚上都不一样。

![新的天空](docs/sky.png)

### 灯光

- 灯具、灯笼、蜡烛、屏幕会发光，照亮周围。
- 下雨时地面会变湿，屋檐下不会淋到雨。
- 角色的打光保持游戏原本的样子。

![灯光](docs/lights.png)

### 两种新天气：下雪、烟火

游戏原本的天气菜单里会多出"下雪"和"烟火"两个按钮。

![天气菜单](docs/weather-menu.png)

- **下雪：** 天空飘雪，地面、屋顶、桌面和树叶上慢慢积起白雪。
- **烟火：** 海面上空燃放烟火，海和云都会被照亮。

![下雪](docs/snow.png)

![烟火](docs/fireworks.png)

新天气只有你自己看得到，不会影响其他玩家。

## 操作

- **F6：** 开关模组，可以快速比较开和关的差别。
- **菜单里的「光影」：** 在天气菜单的「上帝光」下面，和 F6 是同一个开关。
- **F5：** 打开调整面板，可以调整亮度、雾、云量等效果。

## 安装方式

### 第 1 步：安装 MelonLoader

1. 打开 [MelonLoader Installer 官方下载页](https://github.com/LavaGang/MelonLoader.Installer/releases)。
2. 下载安装器并打开。
3. 在安装器里选择 gogh 的 `gogh.exe`。
4. 版本选 **MelonLoader 0.7.3**，点击 **Install**。

### 第 2 步：启动一次游戏

从 Steam 打开 gogh，看到游戏主画面后关闭游戏。

这一步会自动创建 `Mods` 文件夹。

### 第 3 步：放入 DLL

1. 到 [GoghShaders Releases](https://github.com/TheFool77777/GoghShaders/releases/latest) 下载 `GoghShaders.zip`。
2. 解压 ZIP。
3. 把里面的 `GoghShaders.dll` 放进 gogh 文件夹的 `Mods`。
4. 再次打开游戏，完成。

游戏文件夹通常可以从 Steam 找到：

**库 → 右键 gogh → 管理 → 浏览本地文件**

放好之后，文件位置会是：

```text
gogh 文件夹\Mods\GoghShaders.dll
```

## 下载

- [下载最新 ZIP](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.zip)
- [下载 DLL](https://github.com/TheFool77777/GoghShaders/releases/latest/download/GoghShaders.dll)
- [MelonLoader Installer 官方下载](https://github.com/LavaGang/MelonLoader.Installer/releases)

## 确认成功

进入房间后按 **F6**，画面在新旧光影之间切换，就代表成功。

也可以在 `MelonLoader\Logs` 里搜索：

```text
GoghShaders 1.0.0 ready
```

## 已知问题

- 部分房间的海还不支持，会保持游戏原本的样子。
- 烟火只在晚上和黄昏看得到，白天不会出现。
- 屋檐下不会下雨、下雪。
- 如果游戏正在下雨时切到下雪或烟火，游戏的天气会切成晴天，其他玩家看到的也会是晴天。
- 天气和 F5 面板的调整，重开游戏后会恢复默认。
- 光影效果会多用一些显卡性能。觉得卡的话，可以在 F5 面板关掉部分效果。

## 常见问题

### 找不到 Mods 文件夹

先用 MelonLoader 打开一次游戏，看到主画面后关闭，`Mods` 就会出现。

### 可以和其他模组一起用吗？

可以，已和 GoghOptimizer 等模组一起测试。

## 移除

关闭游戏，删除这个文件即可：

```text
Mods\GoghShaders.dll
```

## 其他模组

其他 gogh 模组，安装方式都一样，把 DLL 放进同一个 `Mods` 文件夹就能一起使用：

| 模组 | 内容 | 下载 |
|---|---|---|
| [GoghOptimizer](https://github.com/TheFool77777/GoghOptimizer) | 让游戏更顺、更省资源，帧数更高、进房间更快，还修了几个官方小问题 | [ZIP](https://github.com/TheFool77777/GoghOptimizer/releases/latest/download/GoghOptimizer.zip) |
| [GoghUnlimitedText](https://github.com/TheFool77777/GoghUnlimitedText) | 解除聊天、个人资料、任务的字数限制，想打多少就打多少 | [ZIP](https://github.com/TheFool77777/GoghUnlimitedText/releases/latest/download/GoghUnlimitedText.zip) |
| [freecam](https://github.com/TheFool77777/freecam) | 突破房间的镜头边界，单人房与多人房都能自由拉远、移动视角 | [ZIP](https://github.com/TheFool77777/freecam/releases/latest/download/freecam.zip) |
| [GoghPetChat](https://github.com/TheFool77777/GoghPetChat) | 桌宠模式头上显示自己和室友的任务，点一下就能直接修改 | [ZIP](https://github.com/TheFool77777/GoghPetChat/releases/latest/download/GoghPetChat.zip) |

## 作者

**yakou**

## 授权

[MIT License](LICENSE)
