# S10：独立场景验证后处理

## 1. 本次新增了什么

- [S10_PostProcessingPreview场景](../../../../Assets/ShaderLearning/Scenes/S10_PostProcessingPreview.unity)：复用正式双角色、消融与火星，加入血液及有碰撞的地面、后方矮墙。
- [独立Profile](../../../../Assets/ShaderLearning/Settings/S10_PostProcessingPreviewProfile.asset)：以正式SceneProfile为基础调整冷暗氛围：Bloom为Threshold 0.9、Intensity 0.7、Scatter 0.6，曝光-0.45、对比度10、饱和度-10、白平衡温度-10、暗角0.18，初始使用Neutral。
- [预览按钮脚本](../../../../Assets/ShaderLearning/Scripts/S10_PostProcessingPreview.cs)：播放已有正式效果，切换全部后处理、Bloom及Neutral/ACES，不新增效果算法。

独立场景创建时，正式战斗场景与SceneProfile保持原样。2026-10-21用户认可Neutral和增强Bloom后，已将确认的Profile配置及冷暗灯光接入正式SampleScene；独立预览仍单独保留，原消融预览和正式效果代码未改。本场景没有存档界面、战斗AI或自动场景重载，进入Play就能观察。

## 2. 按钮怎样接入已有功能

```text
Unity调用Awake
  → previewVolume.profile创建运行副本
  → 取得副本中的Bloom与Tonemapping

Unity调用OnGUI → 点击对应按钮
  → 播放/重置：调用CharacterDissolve已有入口
  → 固定45%：先ResetDissolve停止自动播放，再SetDissolveAmount(0.45)
  → 喷血：调用正式BloodHitEffect.Play
  → 全部后处理：切换相机renderPostProcessing
  → Bloom：只切换运行副本的Intensity，0关闭、原配置强度开启
  → 色调映射：只切换运行副本的Neutral/ACES
```

左右角色使用同一个相机，所以后处理切换同时影响两侧。两侧用于对照“完整角色”和“正在消融的角色”，并非左边无后处理、右边有后处理。

退出时释放运行Profile及其组件副本。按钮不会把对照状态写回Profile资产；重新进入Play恢复初始配置。

## 3. 进入Unity后按这个顺序验证

1. 保存当前工作，单独打开`Assets/ShaderLearning/Scenes/S10_PostProcessingPreview.unity`。Game视图用16:9，例如1280×720，然后进入Play。
2. 保持两侧完整，点击“全部后处理：开/关”，观察角色、地面与背景整体明暗，再恢复开启。
3. 点击“播放左侧消融”，右侧保持完整。观察身体亮边、火星、阴影与普通表面的区别；如需稳定比较，点击“固定45%消融”，两侧保持中间进度，火星仍继续运动。
4. 保持全部后处理开启，切换Bloom，观察轮廓外新增的光晕；再比较Neutral和ACES的亮部与黄橙色。每次只切换一项。
5. 点击“重置两个角色”，再点击“右侧喷血一次”。血滴从右角色附近向后喷，快些到达矮墙的血滴可以留下墙面血迹，其余落地；重复数次观察血液在当前曝光下是否过亮。
6. 在同一镜头下保留“后处理关闭”“开启Neutral”“开启ACES”截图即可。本轮不要求采集性能报告。

按钮只改变运行副本。要保存新的初始参数，退出Play，在Project直接选中本场景的独立Profile修改，再重新运行；它不会自动同步回正式SceneProfile；本次正式接入是一次明确的参数同步。

地面与矮墙分别使用Ground、Obstacle层和实体BoxCollider，复用血液原有碰撞规则。静止角色与固定灯光便于分辨后处理差异，最后仍需回正式场景确认完整战斗画面。已有血迹表现的其他排查进度另行保留，本场景创建不代表那些问题已修复。

## 4. 冷暗氛围的当前参数

2026-10-21按用户反馈调整独立场景，参数作为第一版起点，实际明暗由用户在Unity确认。

| 位置 | 当前配置 | 作用 |
| --- | --- | --- |
| Directional Light | 强度0.8，颜色RGB(0.84, 0.9, 1) | 减少直射亮度，给普通表面轻微冷感 |
| Environment Lighting | Gradient，天空(0.1, 0.12, 0.16)，水平(0.05, 0.06, 0.08)，地面(0.02, 0.025, 0.035) | 为使用环境光的材质提供较弱的冷色补光 |
| Color Adjustments | Post Exposure -0.45、Contrast 10、Saturation -10 | 压低整体亮度，适当降低鲜艳程度 |
| White Balance | Temperature -10、Tint 0 | 轻微偏冷，保留暖色余烬和红色血液 |
| Lift, Gamma, Gain | 三项均为(1, 1, 1, 0)并勾选覆盖 | 取消默认Profile继承的暖色Lift与Gamma提亮 |
| Tonemapping | Neutral | 用户反馈ACES过暗，改用Neutral，仍可用按钮对照ACES |
| Bloom | Threshold 0.9、Intensity 0.7、Scatter 0.6 | 降低亮部提取门槛、加强光晕并适当扩大范围 |
| Vignette | Intensity 0.18、Smoothness 0.4 | 温和压暗画面边缘 |

用户反馈原Bloom不明显，本次将Threshold从1.1改为0.9、Intensity从0.3改为0.7、Scatter从0.45改为0.6，保留曝光和发光材质参数。降低灯光不会直接降低Shader的自发光，但曝光、调色与色调映射仍会改变余烬的最终显示。当前正式消融Shader只计算主光与自发光，没有环境光项，因此环境光设置不会补亮其背光面。

重新进入Play后确认默认显示Neutral，先看完整角色能否辨认，再固定45%消融切换Bloom，观察身体轮廓外的光晕和火星周围的扩散，并确认亮边保留黄橙色。若整体过暗，优先把Post Exposure从-0.45调回-0.2；冷色过重则先把Temperature从-10调回-5。冷暗预览调节时没有修改正式SceneProfile；用户确认后已按下一节接入正式场景。共用PC_RPAsset保持原样。

## 5. 正式战斗场景接入与验证

已将当前独立Profile的组件配置同步到正式SceneProfile，保留正式资产名及GUID。SampleScene原有优先级10的Volume继续引用该资产；主光与环境补光同步为本节冷暗配置，保留正式天空盒、主光方向、阴影和相机。正式场景原主光启用了5000K色温，本次关闭色温叠加，直接使用冷色灯光颜色。

退出Play后打开正式SampleScene，按原有存档/开始游戏流程进入战斗，确认：

1. 普通移动和锁定时，角色动作、敌人轮廓和道路仍可辨认。
2. 实际命中时的血滴和地面/墙面血迹可辨认；死亡消融与火星有光晕，亮边不会大面积发白。
3. 背包、菜单暂停和场景重新加载后，整体观感保持一致；本次没有新增控制Volume的运行脚本。

若正式环境仍偏暗，先只调正式SceneProfile的Post Exposure，不用反复更改所有材质。独立预览的认可不等于正式战斗已验证。正式场景确认后，下一项是[阶段任务§7.2](../开发/Shader_阶段开发任务.md)中的Frame Debugger观察练习。

## 6. 当前检查结果

[检查脚本](../../../../.workbuddy/validation/shader-s10-preview/RunChecks.py)已核对场景内部引用、外部资产、地面和矮墙碰撞、运行Profile副本路径，并完成独立Unity引用C#编译。创建时核对正式场景、原预览、正式Profile和效果脚本没有变化。

冷暗调整后核对了场景、Profile内部引用与新增组件脚本GUID；本次没有修改C#，没有重复编译。用户已认可独立预览的Neutral与增强Bloom观感；这不扩大为所有按钮、粒子碰撞或性能均已验证。正式接入后核对了Profile组件一致、原GUID和Volume引用保留，场景变化只在主光及环境补光；没有运行Unity，正式实战仍待用户验证。
