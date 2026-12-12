# Boss 二阶段特效调研与方案

> 来源为敌人动作验收工程。方案、参考资料及待办保留原记录；主工程接入状态见[合并边界](../../开发/敌人动作验收_实施与合并边界.md)。

调研对象是 `GreatswordB5` 保存的 E03 大剑兵。参考《黑暗之魂 3》不死队的视觉方向，给暗色装备加余火，给挥剑动作加短火弧，让左眼红光与红色拖尾从兜帽开口露出。建议把最亮的颜色留给剑刃，让玩家先看清武器和动作。本文依据场景、资源、源码和已有截图整理，参数是试做起点，最终画面和开销待实际验证。

## 1. 当前资源和接入位置

| 项目 | 已核对的现状 |
| --- | --- |
| Boss 和装备 | 战斗对象是 `E03 大剑兵`，用 Dark Angel 的 `SKM_k25_Full`，与场内展示台上的 E03 是两个实例。肩甲、兜帽、长披风及飘带可分别选中。`SKM_K25_Cloack.002` 和五根肩部飘带已有 Unity Cloth。布料保留原贴图的透明裁剪、双面显示和哑光材质。现有截图中，兜帽开口较深，长披风和飘带在挥剑时会甩开。 |
| 大剑 | `WeaponHandleRight → SM_Sword_3 → W16 刀身`。`W16 刀身`负责显示，使用 `M_Sword3_01`、`M_Sword3_02` 和内置管线兼容的 `EnemyPreview/Weapon ORM` 着色器。可见剑全长约 2.6 米。`SM_Sword_3` 上的伤害盒覆盖实际刃段，部分跃劈会收窄到刀身中段。站定时剑靠肩，火焰过大会盖住头和肩的起手动作。 |
| 动作 | 现有 `GreatswordEnemy.controller` 和 `GreatswordMoveCatalog` 已有地面强化 `Buff`、地面连斩、奔袭斩、旋风斩及空中下劈等。单刀和地面四连斩已有 `OpenGreatswordWindow`、`WeaponDisable` 动画事件。空中下劈 2 的现有验收画面可以用来检查火焰是否盖住举剑与下砸的区别。 |
| 场景配置 | `GreatswordB5` 的 `Ground` 有网格和地面碰撞体。`OnGroundSensor` 已向控制器报告接地，Boss 分支只给出接地结果。主相机开启高动态范围（HDR），目前场景配置未见 Bloom（泛光）后处理。 |

[B5 场景](../../../../../../敌人动作验收/Assets/Scenes/Tests/GreatswordB5.unity) · [K25 预制体](<../../../../../../敌人动作验收/Assets/ThirdParty/IronSpear%20Content/Cursed_Legion/Dark%20Angel/Prefabs/SKM_k25_Full.prefab>) · [Boss 站定与挥剑](../../证据/Evidence/B5K25Ribbons/Boss-站定与挥剑.png) · [空中下劈 2 验收画面](../../证据/Logs/Greatsword-204921/R12-空中下劈2.png) · [大剑安装代码](../../../../../../敌人动作验收/Assets/Editor/GreatswordBossAppearance.cs) · [动作目录](../../../../../../敌人动作验收/Assets/Art/Animator/Enemies/Greatsword/GreatswordMoveCatalog.asset)

验收工程的默认渲染管线和各质量档都未设置渲染管线资产，因此使用 **Built-in 内置渲染管线**。 [接地检测](../../../../../../敌人动作验收/Assets/Scripts/OnGroundSensor.cs) · [图形设置](../../../../../../敌人动作验收/ProjectSettings/GraphicsSettings.asset) · [质量设置](../../../../../../敌人动作验收/ProjectSettings/QualitySettings.asset) · [Unity 渲染管线判定](https://docs.unity3d.com/6000.4/Documentation/Manual/srp-setting-render-pipeline-asset.html)

## 2. 正式工程的死亡消融怎么借用

正式 `DarkSouls-main-8a58218a` 的 `SampleScene` 已在 `EnemyHandle` 上接入这套效果。`ActorManager.Die()` 启动 `EnemyDeathDissolve.PlayAfterDeath()`。它等普通死亡或处决倒地动画播完，关闭移动和碰撞，再让 `CharacterDissolve` 在约 3 秒内把进度从 0 推到 1。材质根据噪声逐步裁掉身体和装备的像素，裁剪边缘带焦黑和黄白到橙红的亮边。`DissolveEmbers` 在消融期间烘焙一处身体蒙皮网格，从正在裁剪的边缘发射炭屑。最后等炭屑散尽，隐藏整名敌人。验收工程已有同名脚本，B5 的 E03 场景配置未挂接这套死亡效果。 [正式场景](../../../../../Assets/UnityDefaults/Scenes/SampleScene.unity) · [死亡流程](../../../../../Assets/Scripts/Effects/EnemyDeathDissolve.cs) · [消融着色器](../../../../../Assets/Shaders/Effects/CharacterDissolve.shader) · [余烬脚本](../../../../../Assets/Scripts/Effects/DissolveEmbers.cs) · [正式消融说明](../../../../渲染/第一批/学习/Shader_正式消融与余烬_整理与验证.md)

`DissolveNoise.png` 可以作为制作焦边和亮缝遮罩的素材，`EmberAtlas.png` 是四格带亮裂纹的炭屑图，可以给装备的少量飞屑使用。火苗、拖影和地面焦痕分别需要适合自身形状的贴图。正式着色器依赖通用渲染管线（URP），B5 的材质需要适配内置管线。把死亡消融固定在中间进度仍会在装备上挖出缺口。常驻燃烧应使用保留原轮廓的自发光材质，粒子从几个固定挂点飞出即可，避免在整场二阶段不断烘焙蒙皮。 [消融噪声](../../../../../Assets/Art/Textures/Effects/DissolveNoise.png) · [炭屑图集](../../../../../Assets/Art/Textures/Effects/EmberAtlas.png) · [炭屑着色器](../../../../../Assets/Shaders/Effects/EmberParticle.shader)

## 3. 四种效果怎么做

### 大剑冒火

- **沿用剑和动作。** 挂点放在实际的 `W16 刀身`，以刃根和刀尖定位，让特效跟随扛肩、双手握剑和空中转剑。平时沿刃段摆少量短火苗，剑柄和护手保持清楚。现有 W16 着色器没有自发光贴图入口，首版可以直接在刃段加窄的发光面片和小火苗，继续使用原材质显示剑身。如果希望刀面本身也烧红，再给 Boss 专用剑材质增加刃缘发光遮罩。
- **挥剑时生成独立短尾。** 首版在靠近刀尖的刃段放一个 `TrailRenderer`，用窄火纹和透明渐变，先试 **0.12～0.20 秒**。用强化状态和现有经过检查的挥砍窗口控制生成。B5 首版可在动画更新后读取这把剑的伤害盒开关，保持原动画事件和伤害逻辑。收招或受击打断时停止生成，已有尾迹很快淡去。普通收剑、扛肩和摆位期间保持常驻小火苗，摆位重置时清空旧尾迹。如果单挂点画不出下劈的刃面方向，再用刃根和刀尖两点生成短带。 [武器事件入口](../../../../../../敌人动作验收/Assets/Scripts/Manager/WeaponManager.cs) · [W16 着色器](../../../../../../敌人动作验收/Assets/Art/EnemyAssetGallery/WeaponORMPreview.shader) · [Unity 拖尾组件](https://docs.unity3d.com/6000.4/Documentation/Manual/class-TrailRenderer.html)

### 装备燃烧

- **先点肩甲接缝、胸甲少数位置和披风破边。** 依据 K25 的贴图坐标做局部发光图。金属用细橙红亮缝，布料用较暗的焦边和稀疏亮点。沿用原贴图、法线、金属度、光滑度、双面和透明裁剪。现有护甲和双面布料着色器已有 `_EmissionMap` / `_EmissionColor`，首版可用 Boss 专用材质调节这些位置的亮度。焦黑需要加深时，再给选中的表面做底色副本。使用 Boss 自己的材质和参数，避免同时点亮试装玩家和展台。 [双面布料着色器](<../../../../../../敌人动作验收/Assets/ThirdParty/IronSpear%20Content/Cursed_Legion/Common/StandardTwoSided.shader>) · [K25 披风材质](../../../../../../敌人动作验收/Assets/Art/Models/YBot/K25/Materials/M_k25_Cape_Matte.mat)
- **让余烬随布摆动。** 披风和飘带上的发光图直接画在现有材质上，会随 Cloth 网格变形。少量飞出的炭屑可以从肩背挂点发射，出生后在世界中飘散。已有飘带就会扫过角色两侧，避免在每根带尖都叠加火苗。若第一版太静，再用噪声让亮缝轻微明暗变化，首版先用材质与稀疏炭屑把覆盖范围定下来。 [Boss 飘带逐片对照](../../证据/Evidence/B5K25Ribbons/Boss-逐片显隐.png)

### 地面留下痕迹

- 地面火和焦痕均为纯视觉，玩家穿过火苗或踩到焦痕时不掉血。强化完成后，只在 Boss **接地且实际移动**时，按走过的距离在脚下落点。每 **0.6 米**尝试一处，至少间隔 **0.25 秒**，最高每秒 4 处。原地转身、停步和腾空期间停止生成。落地或瞬移时重置采样起点，避免补出跨空或跨场的一整条线。落点确认时才向下取 `Ground` 的交点和法线，面片沿法线抬几毫米，减少与地面重叠闪烁。首版用脚下取样，若画面需要左右脚印，再考虑脚步事件和脚骨位置。
- 每处火苗约 **1.2 秒**，从亮到暗后熄灭。焦痕共约 **6 秒**，前 3 秒保留，后 3 秒逐渐透明。先用两套世界空间粒子，一套短火，一套静止的贴地面片，每个落点各发一枚。新增带透明边缘的焦痕图和内置管线材质，火苗与剑可以共用火焰贴图。用原生粒子上限将火点限制为 **6 处**、焦痕限制为 **24 处**，高速跑动、侧闪和旋风斩时也能控制数量。贴地血迹已有独立世界节点、法线定位、淡出与清理做法，可以参考 `BloodGroundMarks`，接地位置直接取自 Boss 的移动，省去逐粒子的物理碰撞。 [贴地血迹实现](../../../../../../敌人动作验收/Assets/Scripts/Effects/BloodGroundMarks.cs) · [Unity 粒子系统主模块](https://docs.unity3d.com/6000.4/Documentation/Manual/PartSysMainModule.html)

### 左眼发光

- `SKM_k25_Full` 有 `head` 骨和独立头部网格，预制体里未见可直接点亮的独立左眼节点。在 `head` 下按角色自身的左眼位置建挂点。以左眼所在的高度为准，把发光点放在兜帽开口前缘略外，调到正面看起来仍像从左眼发光。使用小红色发光点和带柔边的光晕，保留墙体等场景物件的遮挡。
- 红色拖尾从同一挂点向前、向外上方飘，先试 **0.2～0.35 秒**。优先让短尾随头部转动，使发射方向始终离开布面。验收时从正面、左右侧面和低角度观察，红光与红色拖尾在转头、举剑和收势时都要清楚可见，兜帽不能遮住任何一个。挂点偏移和拖尾方向以实际动作画面为准。 [K25 头骨和兜帽](<../../../../../../敌人动作验收/Assets/ThirdParty/IronSpear%20Content/Cursed_Legion/Dark%20Angel/Prefabs/SKM_k25_Full.prefab>) · [Unity 粒子系统主模块](https://docs.unity3d.com/6000.4/Documentation/Manual/PartSysMainModule.html)

## 4. 开始、持续和结束

现有流程会在半血排队，等当前动作结束，空中先落地，再以 0.33 倍速播 `Pack_Buff`。`Buff.anim` 的源片在 **0.70 秒**调用 `ApplyGreatswordBuff`，转发给 `GreatswordEnemyController.ApplyBuff()`。该帧进入 `Finishing`。收势和混合结束后进入 `Empowered`，`IsBuffed` 才变为真。建议未来用一个挂在 E03 上的特效组件，使用这两个现有时点，避免再按血量或硬编码播放秒数维护一套阶段判断。 [半血强化现状](../../开发/敌人AI_B5_决策树设计.md#半血强化) · [大剑兵控制器](../../../../../../敌人动作验收/Assets/Scripts/Controller/GreatswordEnemyController.cs) · [强化动画](../../../../../../敌人动作验收/Assets/Art/Animator/Enemies/Greatsword/Buff.anim)

第一步在现有动作的施力帧点燃大剑。火光从刃根窜到剑尖，随后收成薄火。后续考虑在同一帧点亮左眼，装备余烬稍后渐亮。收势结束、强化生效后，计划让 Boss 接地移动时留下地面痕迹。 [阶段开发任务](../../开发/Boss二阶段特效/Boss二阶段特效_阶段开发任务.md#1-大剑点燃)

| 时点 | 大剑 | 装备 | 地面 | 左眼 |
| --- | --- | --- | --- | --- |
| 半血排队、上一招收尾 | 等强化动作 | 保持原外观 | 暂停生成 | 熄灭 |
| 强化施力帧 | 火从刃根窜到剑尖，再收成薄火 | 肩甲与披风破边稍后渐亮 | 等恢复行动后采样 | 红点点亮，红丝渐起 |
| 强化完成至死亡 | 小火常驻，挥砍窗口出短尾 | 局部发光，少量炭屑 | 仅接地移动时生成 | 小红点持续，少量红丝随头部动作飘出 |
| 死亡或退出强化 | 熄灭薄火。后续接入拖尾时停止采样，让已有尾迹淡去 | 内置管线材质退回原亮度，已有炭屑散尽 | 已有火点与焦痕按各自寿命淡去 | 停止发射，红点快速熄灭 |

`GreatswordEnemyController` 已有 Timeline 锁定或停用时将未完成强化退回 `Pending` 的路径。接入时要让刚点亮的特效随这次回退熄灭，再次执行施力帧时可以重新点火。死亡时 `IsBuffed` 随 `IsDead` 变为假，施力到收势之间死亡也走熄灭。停用、重开场景或手动重置时清理拖尾和特效实例。真正死亡时可让留在世界里的地面痕迹自然淡完，重开时清除它们。 [死亡入口](../../../../../../敌人动作验收/Assets/Scripts/Manager/ActorManager.cs) · [B5 验收面板](../../../../../../敌人动作验收/Assets/Scripts/Testing/EnemyCombatB4Panel.cs)

