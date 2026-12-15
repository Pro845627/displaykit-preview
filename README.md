# DisplayKit Preview（真实 Northwood.SCPSL）

用于在**不启动游戏**的情况下预览 SCP:SL 15.0 DisplayKit UI 的离线工具。

它和原来的 [displaykit-preview](https://github.com/sl-plugins-cement/displaykit-preview) 最大的区别是：

- **不再使用预测版 stub。**
- 场景代码直接引用工作区根目录的 `Northwood.SCPSL.dll`，调用真实的 `DisplayCanvas`、`DisplayElement`、`DisplayText` 等 API。
- `Spawn` / `Show` / `Hide` / `Destroy` 等真实 DisplayKit 服务端代码会被实际执行；预览运行时用假的 Mirror 连接接收这些调用产生的消息。
- 画布树、样式、观察者状态直接读取真实 DisplayKit 对象，再交给原项目的 HTML 渲染器显示。

因此，**如果 wiki 上写了某个实际源码中不存在的 API（例如 `Spacing.Padding`、`IDisplayElement.AddText`），这里会直接编译失败**，不会出现“预览能跑、进游戏编译不过”的情况。

> 注意：这里运行的是真实的 **服务端 DisplayKit 代码**，不是游戏客户端的 `UIDocument`/`VisualElement` 渲染。像素效果仍由 HTML 渲染器近似（它和 Unity UI Toolkit 的差异见文末）。

---

## 环境要求

| 需要什么 | 说明 |
|---|---|
| 工作区根目录的 `Northwood.SCPSL.dll` | 你已经放在 `..\Northwood.SCPSL.dll`。项目通过 [DisplayKitPreview.props](DisplayKitPreview.props) 引用它 |
| SCP:SL Dedicated Server 的 `SCPSL_Data\Managed` | 提供 `Mirror.dll`、`UnityEngine.*.dll` 等依赖，版本要与根目录 DLL 对应 |
| .NET 8 SDK | 运行/构建 `DisplayKit.Preview.Runner`（host 是 net8.0） |
| .NET Framework 4.8 targeting pack | `DisplayKit.Preview` 和 `scenarios/Examples` 现在都是 **net48** |
| Conda base 的 Python | 用于执行 `dkpreview.py`；下面命令统一使用 `conda run -n base python ...` |
| Edge 或 Chrome（可选） | 只有 `png` 命令需要；平时用浏览器打开 live 页面即可 |

当前目标框架：

- `scenarios/Examples/Examples.csproj`：`net48`
- `src/DisplayKit.Preview/DisplayKit.Preview.csproj`：`net48`
- `src/DisplayKit.Preview.Runner/DisplayKit.Preview.Runner.csproj`：`net8.0`（只负责加载并执行 net48 场景）

`Examples` 和 `Preview` 设为 net48 后，会通过 `DisplayKitPreview.props` 自动引用真实游戏 DLL 所需的 `netstandard.dll` facade；`.props` 要在 `<TargetFramework>` 之后再 Import。

默认会尝试这些 Dedicated Server 路径：

- `E:\SteamLibrary\steamapps\common\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed`
- `D:\SteamLibrary\...`
- `C:\Program Files (x86)\Steam\...`
- `C:\SteamLibrary\...`

如果游戏装在别处，构建前设置：

```powershell
$env:ScpslManaged = 'D:\你的路径\SCP Secret Laboratory Dedicated Server\SCPSL_Data\Managed'
```

运行时也识别同样的环境变量。

---

## 快速开始

在 `DisplayKitPreview` 目录下执行：

```powershell
conda run -n base python dkpreview.py watch scenarios\Examples
```

它会在 `http://127.0.0.1:8765/html/index.html?dir=out/Examples` 启动页面。浏览器打开后：

- **Scenario**：选择 `welcome`、`health`、`visibility`、`late-join`。
- **Frame / Viewer**：切换每个玩家看到的画面。
- **Resolution / Scale**：切换分辨率和 PanelSettings 缩放假设。
- **boxes / fonts**：查看元素边框、字体与缺字。

修改 `scenarios\Examples` 下的 `.cs` 文件后会自动重新构建并刷新页面。如果 UI 代码在别的目录，加：

```powershell
conda run -n base python dkpreview.py watch scenarios\Examples --watch path\to\your\Ui
```

停止服务器按 `Ctrl+C`。

也可以先激活 conda base（`conda activate base`）再执行 `python dkpreview.py ...`；目录里的 `start.bat` 是同样的 watch 启动流程。

一次性生成场景（不启动服务器）：

```powershell
conda run -n base python dkpreview.py run scenarios\Examples
```

生成 PNG（需要能在当前桌面会话中运行 Chrome/Edge headless）：

```powershell
conda run -n base python dkpreview.py png scenarios\Examples --scenario welcome --frame 0 --out out\png\welcome.png
```

如果 headless 浏览器因权限或沙箱失败，直接使用 live 页面即可。

---

## 示例

示例 UI 全部在 [scenarios/Examples/Ui](scenarios/Examples/Ui)：

- [WelcomeHud.cs](scenarios/Examples/Ui/WelcomeHud.cs)：全局 Canvas、居中卡片、继承的文字颜色、边框和阴影。
- [HealthHud.cs](scenarios/Examples/Ui/HealthHud.cs)：每个玩家一个 Canvas，用 `Spawn(ReferenceHub)` 单独发送；每帧更新血量和进度条。
- [BannerHud.cs](scenarios/Examples/Ui/BannerHud.cs)：全局 Canvas、`DefaultVisibility = Hidden`、`Show/Hide`、按玩家控制可见性。

对应的场景在 [Scenarios.cs](scenarios/Examples/Scenarios.cs)。`late-join` 还覆盖了全局 Canvas 在新玩家加入后自动收到观察者的行为。

生成的示例场景也放在 `examples/` 下，所以直接打开 `html/index.html` 不传 `dir` 时也能看样例。

---

## 编写自己的场景

### 1. 新开一个场景项目

复制 `scenarios\Examples`，或新建一个这样的 `.csproj`：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <!-- 场景项目建议与插件一致：net48。 -->
    <TargetFramework>net48</TargetFramework>
    <LangVersion>latest</LangVersion>
    <Nullable>disable</Nullable>
  </PropertyGroup>
  <!-- 必须在 TargetFramework 之后再 Import，net48 才能自动引用 netstandard 2.1 facade。 -->
  <Import Project="..\..\DisplayKitPreview.props" />
  <ItemGroup>
    <ProjectReference Include="..\..\src\DisplayKit.Preview\DisplayKit.Preview.csproj" />
    <!-- 也可以把外部插件源码直接编进来 -->
    <!-- <Compile Include="..\..\..\MyPlugin\Ui\**\*.cs" Link="MyUi\%(RecursiveDir)%(Filename)%(Extension)" /> -->
  </ItemGroup>
</Project>
```

`scenarios/Examples/Examples.csproj` 还演示了**显式引用核心 DLL**的写法：

- 在项目属性中设置 `<DisplayKitExplicitCoreReferences>true</DisplayKitExplicitCoreReferences>`，关闭 `.props` 自动添加的重复引用；
- 在项目文件中显式声明 `UnityEngine.UIElementsModule`、`UnityEngine.TextRenderingModule`、`UnityEngine.CoreModule`、`Northwood.SCPSL` 四个 `<Reference>`；
- 路径通过 `.props` 的 `$(ScpslManaged)` 和 `$(NorthwoodScpslDll)` 变量取得。复制这个 csproj 时请同时保留属性组、Import 顺序和这四个引用。

然后运行它：

```powershell
conda run -n base python dkpreview.py watch scenarios\MyProject
```

场景项目也可以给 `<ProjectReference>` 加上你的插件引用，但**不要引用旧 stub**。本项目只走真实游戏 DLL 的引用路径。

### 2. 写真实的 DisplayKit UI 类

用真实 API，例如：

```csharp
using DisplayKit.Elements;
using DisplayKit.Enums;
using UnityEngine;
using UnityEngine.UIElements;

public sealed class ScoreHud
{
    private readonly DisplayCanvas _canvas;
    private readonly DisplayText _score;

    public ScoreHud(ReferenceHub hub)
    {
        _canvas = DisplayCanvas.Create();
        _canvas.Size.Width = Length.Percent(100f);
        _canvas.Align.AlignItems = Align.Center;
        _canvas.Position.Top = 24f;

        DisplayElement card = _canvas.AddElement();
        card.Size.Width = 360f;
        card.Background.Color = new Color(0.04f, 0.05f, 0.07f, 0.85f);
        card.Border.Radius = 10f;
        card.Spacing.PaddingTop = 12f;
        card.Spacing.PaddingBottom = 12f;
        card.Spacing.PaddingLeft = 16f;
        card.Spacing.PaddingRight = 16f;
        card.Align.AlignItems = Align.Center;

        _score = card.AddText("0 points");
        _score.Text.Font = FontType.RobotoMonoBold;
        _score.Text.FontSize = 22f;
        _score.Text.Color = Color.white;

        _canvas.Spawn(hub);
    }

    public void SetScore(int score) => _score.Content = $"{score} points";
    public void Destroy() => _canvas.Destroy();
}
```

建议让 UI 类只接收它需要显示的值，不要从 `ReferenceHub` 读取游戏状态（原因见下面的“假 ReferenceHub”）。这样场景和游戏插件都能方便地调用它。

### 3. 写场景

```csharp
using DisplayKit.Preview;

public static class MyScenarios
{
    [DisplayKitScenario("score", Description = "Per-player score card")]
    public static void Score(PreviewContext ctx)
    {
        PreviewPlayer alice = ctx.AddPlayer("Alice");

        var hud = new ScoreHud(alice.Hub);
        ctx.Frame("spawned");

        hud.SetScore(40);
        ctx.Frame(1f, "40 points");

        hud.Destroy();
    }
}
```

`PreviewContext` API：

| 成员 | 作用 |
|---|---|
| `AddPlayer(name)` | 按顺序添加玩家（连接 ID 自动为 1、2、…），全局 Canvas 会把它当作迟到玩家 |
| `AddPlayer(connectionId, name)` | 指定连接 ID |
| `RemovePlayer(player)` | 从所有 Canvas 的观察者集合移除该玩家；不销毁 Canvas |
| `Settle()` | 处理构造确认（触发 `OnPlayerCanvasConstructed`）和可见性消息，但不录制帧 |
| `Frame(label)` | 处理确认并录制当前帧 |
| `Frame(seconds, label)` | 推进 `Time` 后再录制 |
| `Time` | 当前模拟时间 |

`Frame` 是录制点。**它会在录制前把 `Constructing` 观察者推进到 `Constructed`**，这样 `Show/Hide` 的真实过滤逻辑才能继续工作。这个时刻仿真的是“客户端已经回包”。

`Settle()` 的用途：如果你的 UI 在 `Spawn` 之后立刻调用 `Show`，而真实环境里客户端尚未回包，`Show` 会被真实代码忽略；场景可以先调用 `ctx.Settle()`，再 `Show()`，模拟客户端已确认后的情况。

---

## 运行时实现（为什么它不依赖 stub）

源码的主要位置：

| 文件 | 作用 |
|---|---|
| [PreviewWorld.cs](src/DisplayKit.Preview/PreviewWorld.cs) | 假 Mirror 连接、假 `ReferenceHub`、构造确认、观察者与每个玩家的可见性 |
| [SceneRecorder.cs](src/DisplayKit.Preview/SceneRecorder.cs) | 读取真实 DisplayKit 画布树并输出场景 JSON |
| [PreviewContext.cs](src/DisplayKit.Preview/PreviewContext.cs) | 场景 API、`PreviewPlayer` |
| [PreviewRunner.cs](src/DisplayKit.Preview/PreviewRunner.cs) | 反射发现并运行场景 |
| [Program.cs](src/DisplayKit.Preview.Runner/Program.cs) | 解析游戏程序集、启动 runner |

具体流程：

1. 场景项目直接引用真实的 `Northwood.SCPSL.dll` 和 `DisplayKit.Preview.dll`。
2. Runner 注入一个 fake `NetworkConnectionToClient` 到 `NetworkServer.connections`，但它的 `Send` 只会截获字节，不会真正联网。
3. UI 代码调用真实的 `DisplayCanvas.Create`、`AddText`、`Spawn`、`Show`、`Hide` 等。
4. Runner 用反射调用 DisplayKit 真实的 `InternalPlayerCanvasConstructed`，模拟客户端回传确认。
5. `Show/Hide` 产生的真实 `CanvasVisibilityMessage` 被截获，用于维护每个玩家的可见性。
6. 录制时遍历真实的 `DisplayKitManager.ServerCanvases` 和元素树，读出样式数据，写进原 preview 项目使用的场景 JSON。
7. 浏览器用原项目的 HTML 渲染器（`html/`）绘制。

这意味着：

- 所有 DisplayKit API 都是当前 DLL 的真实 API。
- `Spawn` 的观察者逻辑、`Show/Hide` 的构造状态过滤、`Destroy` 的清理逻辑都是真实代码。
- 没有 stub 里的任何预测类型。

---

## 重要限制

### 1. 这是服务端树预览，不是完整的客户端网络重放

预览读的是**当前真实 DisplayKit 服务端数据**，而不是模拟完整的客户端收包、构造、增量更新过程。因此大多数情况下能反映 UI 设计，但以下情况可能与真实客户端不同：

- **在构造确认前修改的样式/内容**：真实服务端可能丢掉这些更新；预览在 `Frame` 时会看到服务端当前值。
- **在 `Spawn` 之后给 per-player Canvas 新增元素**：真实源码的 add 通知只看 `IsGloballySpawned`，per-player Canvas 的这种动态新增可能不会发给客户端；预览仍会显示服务端树中的元素。
- **`SortOrder` 初值**：先前从反编译源码发现的初始化时序问题，预览不会模拟；预览以 `SortOrder` 属性值排序。
- 删除节点：预览用 `Root.IdToElement` 过滤已 `Remove()` 的元素，尽量按现有客户端可见的树展示，但它不等价于重放全部网络历史。

要验证这些边界，最终还是需要在真实客户端里测试一次。

### 2. 假的 ReferenceHub 只能用于“身份”

`PreviewPlayer.Hub` 是真实的 `ReferenceHub` 类型，但不是正常初始化的游戏对象。它只为了保证这些真实调用能工作：

```csharp
canvas.Spawn(hub);
canvas.Show(hub);
canvas.Hide(hub);
```

它只正确提供 `hub.connectionToClient.connectionId` 之类的连接身份。不要从它读取玩家血量、角色、背包等游戏状态，也不要拿它做 `== null` 比较（UnityEngine.Object 的运算符会调用原生代码）。把需要显示的值作为参数传给 UI 类。

### 3. 构造确认是预览模拟的

真实客户端回包时间不确定；预览会在调用 `Settle()` 或 `Frame()` 时统一确认所有 `Constructing` 观察者。这样可以调试 `OnPlayerCanvasConstructed`，但不能替代真实网络时序测试。

### 4. 只支持 15.0 内置的三种元素

`DisplayCanvas` / `DisplayElement` / `DisplayText`。自定义 `Element<T>` 子类在不修改客户端的情况下无法被真实客户端识别，本工具也不会为自定义类型生成渲染逻辑。

### 5. HTML 渲染是近似，不是 UI Toolkit 本身

渲染器与原始 preview 项目相同，仍以 UI Toolkit Flexbox 规则为目标，但：

- 字体是下载的 Roboto / Roboto Mono / Liberation Sans + Inter；客户端实际字体文件可能有差异。
- PanelSettings 的缩放、默认主题和颜色空间是假设值；可用页面上的 `Scale` 和 `Metrics` 切换。
- CJK 是否回退取决于真实客户端，页面提供 fallback/tofu 两种最坏/最好情况。
- 玩家在设置中关闭 DisplayKit 元素、隐藏 HUD 等客户端行为不会在预览里体现。
- 没有输入事件、图片元素、按钮；这些本来也不是 DisplayKit 的服务端 API。

### 6. 不再统计 `writes`

原 stub 能统计属性赋值次数；真实 DLL 没有公开的赋值计数钩子。场景 JSON 保留 `writes: 0`，页面不再显示这项。真实的网络同步逻辑本身仍由 DisplayKit 执行（只是预览不重放增量更新）。

---

## 配置与故障排查

- **找不到 `Northwood.SCPSL.dll`**：确认它在 `DisplayKitPreview` 的上一级目录，或修改 [DisplayKitPreview.props](DisplayKitPreview.props) 中的 `NorthwoodScpslDll`。
- **找不到 `SCPSL_Data\Managed`**：设置 `ScpslManaged` 环境变量后重新构建。
- **`dotnet build` 报游戏 DLL 版本/依赖错误**：根目录 DLL 和 Dedicated Server 的 Managed 依赖版本要一致。
- **找不到 Python**：显式使用 `conda run -n base python dkpreview.py ...`，或先 `conda activate base`。
- **headless PNG 失败**：使用 live 页面；或设置 `DK_CHROME` 指向可用的 Chrome/Edge。

---

## 来源与许可

- HTML 渲染器、字体、原项目和场景格式的思路来自 [sl-plugins-cement/displaykit-preview](https://github.com/sl-plugins-cement/displaykit-preview)（MIT，许可文件见 [LICENSE](LICENSE)）。
- 本目录把该项目的预测 stub 运行时替换成了真实 `Northwood.SCPSL.dll` 的录制运行时。
- `fonts/` 中的 Roboto、Roboto Mono、Liberation Sans、Inter 字体按 SIL Open Font License 分发，许可文件在字体目录中。
