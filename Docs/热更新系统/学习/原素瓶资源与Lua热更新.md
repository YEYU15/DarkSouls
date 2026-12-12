# 原素瓶资源与 Lua 热更新

## 本次新增了什么

- V3 把背包右侧「物品详情」里的金色原素瓶换成蓝绿色瓶。左侧格子仍展示物品定义里的原图，方便对照。
- 客户端会从同一份清单取图标和 Lua。两样都试用成功才切换。详情已经打开时也会刷新。
- 四个现有热更新脚本负责构建、发布、下载和加载。背包仍通过原来的 `TooltipUI.Show` 显示结果。新增素材是 [AzureFlaskV3.png](../../../Assets/Art/Textures/Inventory/AzureFlaskV3.png)，一瓶提醒的规则在 [V2 的 Lua 源文件](../服务器/源文件/V2/FlaskDetail.lua)。

| 玩家从哪版升到哪版 | 详情图 | 一瓶时额外显示 | 正常需要下载什么 |
|---|---|---|---|
| 首次离线使用 V1 | 金色 | 无 | 随游戏安装 |
| V1 → V2 | 金色 | 仅剩一瓶 | Lua，268 字节 |
| V2 → V3 | 蓝绿色 | 仅剩一瓶 | 图标包，348278 字节 |

表中假设旧版完好、目标版还没下载。首次安装直接遇到 V3，会下载图标和 Lua 两个文件。再次启动同一版只检查清单，内容下载为零。字节数对应这次已发布的文件。

## 从发布到显示

```mermaid
flowchart TD
    A["开发者用 Unity 将蓝绿色瓶制成 Windows 图标包"] --> B["发布工具先放图标和 Lua，最后替换服务器清单"]
    C["玩家启动：准备随包 V1，再恢复本地已启用版本"] --> D["请求服务器清单"]
    B --> D
    D -->|更新兼容且版本更高| E["比对两个文件，复用相同内容，只下载缺少的文件"]
    D -->|离线或没有可用更新| H["背包显示本地可用版本"]
    E --> F["检查字节数和 SHA-256，加载 Sprite，试调用 Lua"]
    F -->|两者都成功| G["保存上一版和当前版记录，然后一起切换图标和说明函数"]
    F -->|任一步失败| H
    G --> I["TooltipUI.Show 显示详情图和对应数量的文字"]
    H --> I
```

### 1. 开发者怎样把一张图发出去

`BuiltInFlaskContentBuilder.BuildV3Icon` 把 PNG 作为 Sprite 打进 **AssetBundle**，也就是游戏运行时能单独打开的资源包。包内给 Sprite 一个固定地址 `flask-detail-icon`。V3 的包在 Unity 内部也有自己的名称，这样旧金色瓶还在屏幕上时，可以先打开新包试读。已准备好可发布的 V3 包，平时演示直接点发布即可。[图标构建代码](../../../Assets/Scripts/HotUpdate/Editor/BuiltInFlaskContentBuilder.cs)

`FlaskContentPublisher.Publish` 先把两份文件放齐，再替换服务器的 `manifest.json`。这就是**版本清单**：例如 V3 需要哪两个文件、各有多少字节、内容指纹是多少。**SHA-256 指纹**由整份文件算出，即使文件长度相同，改一个字也能查出变化。已经发布的版本内容固定，后续修改用新版本号。V3 要求客户端接口版本 2，旧的纯 Lua 客户端会跳过这次更新。[发布代码](../../../Assets/Scripts/HotUpdate/Editor/FlaskContentPublisher.cs)

### 2. 玩家怎样只下载变了的文件

Unity 在首个场景前调用 `HotUpdateChecker.CheckOnStartup`。它先准备 V1，然后由 `RestoreLocal` 检查上次启用的内容，最后再联网。玩家关了游戏，内存里的函数和 Sprite 会释放，C 盘的文件和版本记录仍在。

以 V2 → V3 为例，`PrepareDownloads` 对照服务器清单，依次检查随包文件、目标版本下载目录和当前版本下载目录。旧版 Lua 的指纹与 V3 相同，就复制到 V3 目录。各版有自己的文件，后续回退不依赖另一版目录中的副本。新图标在本地找不到，才发出下载请求。下载先写临时文件，`CommitVerified` 核对字节数和指纹，通过后才移到正式文件名。[客户端更新代码](../../../Assets/Scripts/HotUpdate/HotUpdateChecker.cs)

### 3. 文件怎样变成屏幕上的图和字

`ActivateVerified` 检查图标和 Lua，再调用 `FlaskDetailContent.Activate`。图标和文字在这里各走一步，最后一起启用。[内容加载代码](../../../Assets/Scripts/HotUpdate/FlaskDetailContent.cs)

| 图标 | 提示文字 |
|---|---|
| `AssetBundle.LoadFromFile` 打开包。 | `LuaEnv.DoString` 执行 Lua 文件，拿到外层 `return function ... end` 返回的函数。 |
| `ReadIcon` 从新包按地址取 Sprite；V1 和 V2 从旧图集取 `HealingFlask`。 | `LuaFunction.Call` 传入物品编号、格内数量和原说明。Lua 内层的 `return` 把显示文字交回 C#。 |
| 从 V1 升到 V2 时图标相同，直接使用内存里的金色 Sprite。 | 切换前用 1 瓶和 2 瓶各调一次。脚本有语法错误、调用报错或返回值类型不对，都会中止切换。 |

例如你的格子有 **58 瓶**。`TooltipUI.Show` 先取得物品的原图和原说明，再调用 `FlaskDetailContent.Apply`。它把详情图换成蓝绿色 Sprite，把 58 传给 Lua；Lua 返回原说明。UI 最后把 Sprite 赋给 `icon.sprite`，把文字赋给 `label.text`。如果只有一瓶，Lua 才多返回一行提醒。实际库存和治疗量由原有玩法代码管理。[背包显示代码](../../../Assets/Scripts/Inventory/UI/TooltipUI.cs)

这里一直使用已有的 xLua 接口传三个参数。只改 Lua 里的文字或数量判断，按新版本发布 Lua 即可，无需点 XLua 菜单的「生成代码」。给已发布的 Lua 加注释也会改变指纹。阅读代码时可以打开[单独保存的 V2 Lua 讲解版](FlaskDetail_V2_讲解版.lua)。

如果更新完成时背包已经打开，`Changed` 事件会通知详情面板。`OnEnable` 登记监听，真正切换成功时才执行 `RefreshFlask`。它用当前格的数量重新调用 `Show`，玩家可以一直选中原素瓶。

### 4. 失败后玩家会看到哪一版

- **正在下载或试读 V3 时失败**：背包继续用已加载的 V2。下载文件存在，只说明它到过这台电脑；`active.json` 记录的才是成功启用的版本。
- **从 V2 升到 V3 后，本地图标损坏**：启动时先试 `active.json`，不成功再试 `previous.json` 对应的整套 V2。这叫**回滚**。V2 也损坏时回到随包 V1。联网后，客户端还可以重新下载、修复损坏的版本。
- **中途关游戏**：退出令牌取消正在进行的操作。正式文件和版本记录都先写临时文件再替换；重新启动会重新检查，只有内容完整并且能加载才会使用。

## 文件在哪里

| 打开这个完整路径 | 你能看到什么 |
|---|---|
| `D:\UnityProjects\DarkSouls-main-8a58218a\Assets\StreamingAssets\HotUpdate\V1` | 随安装包提供的金色图标和 V1 说明 |
| `D:\UnityProjects\DarkSouls-main-8a58218a\Assets\Art\Textures\Inventory\AzureFlaskV3.png` | 开发者制作新版图标用的原图 |
| `D:\UnityProjects\DarkSouls-main-8a58218a\Docs\热更新系统\服务器\源文件` | V2 的 Lua 和 V3 制好的图标包 |
| `D:\UnityProjects\DarkSouls-main-8a58218a\Docs\热更新系统\服务器\发布内容` | 本机 HTTP 服务能提供给玩家的文件。根目录的清单指向当前发布版 |
| `C:\Users\yeyu\AppData\LocalLow\DefaultCompany\DarkSouls\HotUpdate` | 玩家的 `active.json`、有上一版时的 `previous.json` 和各版下载文件 |
| `C:\Users\yeyu\AppData\LocalLow\DefaultCompany\DarkSouls\HotUpdate\Downloads\V3` | 从 V2 更新后可见 `flask-icons.bundle` 和本地复用的 `FlaskDetail.lua` |

## 在 Unity 里演示一次

1. 保持本机更新服务运行。可以先打开 [本机清单](http://127.0.0.1:18765/manifest.json) 查看版本。若服务没开，在 PowerShell 运行下面这一行，保持窗口打开。
   ```powershell
   & 'D:\UnityProjects\DarkSouls-main-8a58218a\Docs\热更新系统\服务器\启动本机服务.ps1'
   ```
2. 这次发布入口已指向 V3。若 C 盘当前是 V2，直接点 **Play**，看 Console 中「复用 V2 已下载文件：FlaskDetail.lua」和「已下载并校验：flask-icons.bundle」。打开背包选中原素瓶，右侧应出现蓝绿色瓶。重复演示时已有 V3 缓存，内容下载可能为零。
3. 停止播放，在运行服务的终端按 Ctrl+C，清空 Console，再点 Play。看到「已从本地恢复 V3」就证明启动时用到了 C 盘。随后联网检查失败也可以继续打开背包。
4. **验证回滚**：在已走过 V2 → V3 且服务关闭的情况下停止播放，把 `C:\Users\yeyu\AppData\LocalLow\DefaultCompany\DarkSouls\HotUpdate\Downloads\V3\flask-icons.bundle` 临时改名为 `flask-icons.bundle.bak`。点 Play 应恢复 V2。详情图变回金色，一瓶时仍显示「仅剩一瓶」。停止播放后把文件名改回来。
5. 已处在高版本、想从头演示时，先停止播放，把整个玩家 `HotUpdate` 文件夹改成一个未使用的备份名，再依次发布 V2、V3，每发布一次就播放一次。这样能重新观察差异下载。存档 `save.json` 在上一级目录。

## 已经验证到哪里

隔离工程用 Unity 6000.4.10f1 构建和加载了 Windows 图标包，用项目的 xLua 调用了实际发布的脚本。在 1、2、58 瓶三种数量下检查了详情取得的 Sprite 名称和文字。测试还记录了客户端发出的文件请求，并分别尝试损坏的下载、指纹正确但无法打开的包、试调用时报错的 Lua、接口版本不兼容，以及离线时当前版和上一版先后损坏。编辑器和 Windows 客户端脚本均通过独立编译。主工程背包截图与完整 Windows 游戏实机录像仍待验收。

## 复习时回答三个问题

- **从 V2 升到 V3，为什么只下载图标？** V3 继续用 V2 的 Lua，两份清单里的 Lua 指纹一致。客户端复用本地脚本，只下载蓝绿色图标包。
- **两个文件都下载好了，为什么还要试用？** 指纹只能说明收到的字节和发布的一致。Unity 还要能取出 Sprite，Lua 还要能用真实参数返回字符串。
- **哪些改动可以只发内容？** 已安装了本版更新器的 Windows 客户端，可以收到符合这些接口的图标和 Lua。修改 C# 加载器、增加 Lua 从未拿到的游戏数据，或更换 xLua 原生插件，通常需要更新客户端程序。

