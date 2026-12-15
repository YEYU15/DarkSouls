# 05. Shader 变体裁剪（IPreprocessShaders）与 URP 未用管线特性精简

- **更新时间**：2026-12-14 19:51:39
- **对应问题**：[00_优化前性能问题诊断报告.md](00_优化前性能问题诊断报告.md#问题-5首次打包-shader-变体编译耗时过长)
- **涉及脚本与资产**：
  - [Step5ShaderVariantOptimizer.cs](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Editor/Step5ShaderVariantOptimizer.cs)
  - [PC_RPAsset.asset](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Settings/Rendering/PC_RPAsset.asset)
  - [Mobile_RPAsset.asset](file:///d:/UnityProjects/DarkSouls-main-8a58218a/Assets/Settings/Rendering/Mobile_RPAsset.asset)

## 一、URP 管线资产未用倍增开关精简

经检索全项目脚本、材质与主关卡配置确认：项目未使用灯光投影花纹（Light Cookies）与灯光分层（Light Layers，`m_ValidRenderingLayers = 0`），关闭这两项后可直接从源头避免 URP 为每个受光 Shader 翻倍生成 `_LIGHT_COOKIES` 与 `_LIGHT_LAYERS` 组合变体：

- `Assets/Settings/Rendering/PC_RPAsset.asset`：`m_SupportsLightCookies = False`，`m_SupportsLightLayers = False`
- `Assets/Settings/Rendering/Mobile_RPAsset.asset`：`m_SupportsLightCookies = False`，`m_SupportsLightLayers = False`
- **完整保留的在用特性**：主光源 4 级联软阴影、Forward+ 渲染路径、附加光源与阴影、屏幕空间环境光遮蔽（SSAO）、指数平方雾（`FOG_EXP2`）、静态光照贴图与树木 `LOD_FADE_CROSSFADE` 过渡（画面表现零改动）。

## 二、`IPreprocessShaders` 自定义变体剔除规则（共 15 个关键字）

裁剪器 `callbackOrder` 设为 `100`（在 Unity 与 URP 内置预裁剪之后执行，仅统计和剔除引擎内置裁剪漏掉的真实冗余变体）：

| 剔除类别 | 对应 Shader 关键字 | 安全依据 |
| :--- | :--- | :--- |
| VR/XR 双目立体渲染 | `STEREO_INSTANCING_ON`、`STEREO_MULTIVIEW_ON`、`STEREO_CUBEMAP_RENDER_ON`、`UNITY_SINGLE_PASS_STEREO` | PC 单屏动作游戏，无 VR 设备渲染需求 |
| DOTS / ECS 渲染 | `DOTS_INSTANCING_ON` | 全项目采用经典 GameObject / MonoBehaviour 架构，未使用 Entities Graphics |
| 实时动态全局光照 | `DYNAMICLIGHTMAP_ON` | 未使用已废弃的 Enlighten Realtime GI |
| 灯光分层与投影花纹 | `_LIGHT_LAYERS`、`_WRITE_RENDERING_LAYERS`、`_LIGHT_COOKIES` | 场景与代码均未使用 Light Layers 与 Light Cookie |
| 贴花 DBuffer | `_DBUFFER_MRT1`、`_DBUFFER_MRT2`、`_DBUFFER_MRT3` | `PC_Renderer.asset` 未挂载 `DecalRendererFeature` |
| 自适应探针体积 APV | `PROBE_VOLUMES_L1`、`PROBE_VOLUMES_L2` | `PC_RPAsset` 使用传统 Light Probes（`m_LightProbeSystem = 0`） |
| 运行时渲染调试宏 | `DEBUG_DISPLAY` | `UniversalRenderPipelineGlobalSettings` 中 `supportRuntimeDebugDisplay = 0` |

## 三、打包变体裁剪实测统计

| 统计指标 | 本次打包实测数值 |
| :--- | :--- |
| 输出包路径 | `D:/UnityProjects/DarkSouls-main-8a58218a/Builds/Release_Compact/DarkSouls.exe` |
| 本次完整打包总耗时 | **`77.4 秒`**（首次未裁剪且无缓存基线曾超 10 分钟） |
| Unity/URP 内置预裁剪后传入变体总数 | `5,389` |
| 本脚本额外精准剔除废变体数 | **`-0`**（额外再减 **`0.0%`**） |
| 最终实际保留进入包体的变体数 | **`5,389`** |

