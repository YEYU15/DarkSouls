# S8b：喷溅方向、小血滴和地面血迹

## 1. 本次新增了什么

- **修正墙面朝向**：地面保留已验证的`Billboard + World`；`Initialize`为墙面调用`CreateMarks(..., true)`，只让墙面使用固定`Mesh + Quad`并关闭Mesh GPU Instancing，继续按碰撞法线设置3D旋转。用户已确认墙面“正面清楚、贴墙，连续命中也不闪”。
- **改变方向**：以攻击者指向受击者、继续飞向受击者身后的方向为主，混入少量挥刀切向和向下分量。出生点也移到背向攻击者的一侧，减少被身体遮挡。
- **调整血滴观感**：速度目前为2.5～4.5，保留轻微拉伸和40度散布角度。尺寸曾缩到0.025～0.065，但实际过小难以看清，目前为0.08～0.14。
- **新增地面血迹**：`BloodGroundMarks`接收实际血滴落地消息，在落点留下小血迹，20秒后淡出结束。敌人消融隐藏后，血迹仍然保留。
- **增加形状**：独立地面图集有4×4共16种血滴、碎点、拖痕和血斑，每处落点随机选一种并随机旋转。空中血滴仍使用原来的图集。
- **补充墙面血迹**：新建`BloodWall`材质和16格`BloodWallAtlas`图集，使用喷溅后向下流淌的形态。`BloodGroundMarks`按法线选择地面或墙面系统，`BloodHitEffect.Awake`传入两种材质；SampleScene的玩家和敌人均已绑定。
- **增加数量、速度和血迹大小**：当前`BloodHitEffect`及SampleScene双方每次64颗；`ConfigureParticles`速度2.5～4.5、寿命1.1～1.45秒；`BloodGroundMarks.CreateMarks`地面、墙面面片0.4～0.7，各系统上限512处。空中血滴尺寸仍为0.08～0.14。
- **本次加密地面血迹、加深颜色**：每次血滴由32增至64颗，增加实际落点，血迹上限由256增至512处；`BloodGround`材质颜色改为较深的红色，不透明度由0.85调到1。墙面材质颜色保留。
- **本次调整密集血迹的混合**：地面、墙面材质使用原生URP的`Multiply`混合，减少血迹重叠时对绘制先后的依赖；继续保留`YoungestInFront`排序，并移除临时碰撞统计日志。

本批不修改扣血规则，保留工作区同时进行的命中停顿改动。

## 2. 调用顺序

```text
WeaponController.LateUpdate → 记录最近两次武器姿势
BattleManager.OnTriggerEnter
  → GetSwingDirection估算接触点的移动方向
  → 计算向受击者身后为主、带少量挥刀切向的喷溅方向
  → 原有TryDamage、HitOrDie → 实际扣血 → BloodHitEffect.Play

血滴由原生粒子系统运动、下落和碰撞
  → Unity调用BloodGroundMarks.OnParticleCollision
  → 读取实际落点和法线
  → 按法线选择地面或墙面图集，Emit一处静止血迹
```

初始化时，[BloodHitEffect.Awake](../../../../Assets/Scripts/Effects/BloodHitEffect.cs)在粒子节点添加[BloodGroundMarks](../../../../Assets/Scripts/Effects/BloodGroundMarks.cs)，直接调用它的`Initialize`准备地面和墙面血迹系统，此时不会产生血迹。

## 3. 武器方向怎样得到

先看[WeaponController.LateUpdate和GetSwingDirection](../../../../Assets/Scripts/Controller/WeaponController.cs)，再看[BattleManager.OnTriggerEnter](../../../../Assets/Scripts/Manager/BattleManager.cs)新增计算。

`LateUpdate`是Unity回调，在动画更新后保存武器挂点的世界矩阵。`GetSwingDirection`由命中检测直接调用：先把世界接触点变成武器的局部点，再用旧矩阵求出这个点之前在哪里，相减得到移动方向。这样手腕原地转动、刀刃绕着手腕移动时，也能算出方向。

碰撞时姿势可能与上一画面帧相同，所以这时再比较更早一帧的记录。它是最近姿势之间的估算，没有重建整段刀刃轨迹。

`BattleManager`先计算从攻击者指向受击者的水平向量`throughDirection`。它也决定受击者背向攻击者的一侧：从这一侧寻找身体表面近似位置，再外推4厘米作为出生点。这里的“身后”按攻击来源确定，不直接读取人物模型的背朝方向。

`ProjectOnPlane(swing, throughDirection)`取出挥刀的切向，再计算`throughDirection + tangent * 0.45 + Vector3.down * 0.15`，归一化后交给`BloodHitEffect.Play`。主方向飞向受击者身后，横斩会左右偏移，刺击则更接近直向后方；粒子的40度锥形模块继续让血滴散开。

`BloodHitEffect.ConfigureParticles`将速度设为2.5～4.5、寿命设为1.1～1.45秒。速度提高后，向上散开的血滴需要更久落地；寿命延长只是给实际碰撞留出时间，不会在没有碰撞时凭空生成血迹。每次喷出64颗，只有实际撞到表面的血滴才留下血迹。

## 4. 落地后怎样留下血迹

先看[BloodGroundMarks.Initialize和OnParticleCollision](../../../../Assets/Scripts/Effects/BloodGroundMarks.cs)。

空中血滴启用`sendCollisionMessages`。真正碰到地面后，Unity才调用同一粒子节点上的`OnParticleCollision`；这不是在命中时立即往脚底贴一张血池。

`GetCollisionEvents`取出实际碰撞位置和法线。`normal.y >= 0.4`使用地面血斑；`-0.4 <= normal.y < 0.4`使用墙面血迹；明显朝下的天花板跳过。每个交点生成一张原生四边形面片，沿法线离开表面4毫米；3厘米对照未改善闪烁，已撤回。

`CreateMarks`目前区分地面和墙面。地面使用已验证的`Billboard + World`：Unity生成四边形，按世界坐标轴对齐，再应用`EmitParams.rotation3D`。墙面使用固定Quad网格，让同一个3D旋转直接作用于网格平面；它不随镜头转。两种路径的区别见[Unity Renderer模块说明](https://docs.unity3d.com/cn/2022.3/Manual/PartSysRendererModule.html)。原注释里“贴地必须用Mesh、不能用Billboard”不准确，已修正；墙面新的实际朝向尚待验证。

血迹使用独立的世界节点，不挂在敌人下面；前15秒保留，最后5秒淡出。每个角色的地面、墙面系统各最多保留512处，离开镜头继续计时，场景刷新时清理。它是小平面，不是投影贴花，跨过台阶边缘或明显弯曲的表面时不会自动贴合整块形状；碰撞物体移动时血迹仍停在原世界位置。

静止血迹使用`YoungestInFront`，按出生时间稳定同一粒子系统内部的绘制顺序；空中血滴仍按相机距离排序。用户曾确认稀疏血迹时闪烁消失，但增加到64处后又复现，本次继续保留排序，并调整血迹材质的混合。

地面使用[BloodGround材质](../../../../Assets/Art/Materials/Effects/BloodGround.mat)和[16格图集](../../../../Assets/Art/Textures/Effects/BloodGroundAtlas.png)，沿用原生URP粒子Shader，没有增加Renderer Feature。图集由内置imagegen生成，[提示词](../../../../.workbuddy/validation/shader-s8b/BloodGroundAtlasPrompt.txt)已保存。

地面材质的`Base Color`改为RGBA `(0.65, 0.25, 0.22, 1)`：减少绿色、蓝色让血迹更深红，将Alpha从0.85提高到1以减少地面颜色透出来。图集自身的透明边缘和最后5秒的淡出仍然保留。

按后续反馈已细化图集的液体层次和边缘，仍保留16种形状和透明背景。实际源文件为1254×1254；Unity导入已取消非二次幂缩图，将最大尺寸设为2048，避免继续缩到1024，各向异性采样设为4以改善斜视地面时的清晰度。尺寸和形状数量没有改变，脚本无需重学；本次编辑提示词见[细化记录](../../../../.workbuddy/validation/shader-s8b/texture-detail/Prompt.txt)。

### 4.1 墙面怎样选择图案和方向

沿新增调用阅读：`BloodHitEffect.Awake → BloodGroundMarks.Initialize → CreateMarks`。`Initialize`分别传入地面、墙面材质，并通过`isWall`选择绘制方式；`CreateMarks`复用原有寿命、尺寸、图集和淡出配置，各创建一个世界节点。墙面分支关闭Mesh GPU Instancing，碰撞接收脚本仍挂在角色的`Blood Spray`上。

碰撞发生后，`OnParticleCollision`用`isGround`决定向哪个系统发射。地面仍将Quad的局部Z轴转向法线，再绕法线随机转动，保留原来的血斑朝向。

墙面不随机转一圈：`Vector3.ProjectOnPlane(Vector3.up, normal)`求世界向上在墙面上的方向，`Quaternion.LookRotation`让Quad的局部Z轴朝向法线、局部Y轴朝向这个方向。图案里的流痕都画在下端，因此贴到不同朝向的墙上后仍向下。

墙面使用[BloodWall材质](../../../../Assets/Art/Materials/Effects/BloodWall.mat)和[独立16格图集](../../../../Assets/Art/Textures/Effects/BloodWallAtlas.png)。图集由内置imagegen生成，带透明背景，[提示词](../../../../.workbuddy/validation/shader-s8b-wall/AtlasPrompt.txt)已保存。流痕是图案里的静态形状，当前不会继续沿墙流动。

墙面图集实际为1254×1254，沿用保留源尺寸、透明边缘、Mip Map和各向异性采样4的导入配置。本次[检查](../../../../.workbuddy/validation/shader-s8b-wall/RunChecks.ps1)已通过表面分类及投影方向检查、两个血液脚本独立编译、双方材质绑定和16格透明内容检查；没有运行Unity，实际显示仍待验证。

### 4.2 密集血迹为什么调整混合

本节只读[BloodGround](../../../../Assets/Art/Materials/Effects/BloodGround.mat)和[BloodWall](../../../../Assets/Art/Materials/Effects/BloodWall.mat)材质的配置，不增加新的方法调用。

普通Alpha混合会受绘制先后影响，先画A再画B和反过来画，颜色可能不同。之前按出生时间排序只稳定了单个粒子系统内部的先后；不同角色的系统、同一时刻出生的血迹仍不能只靠这一项排序来解释或排除闪烁。

目前使用原生`Multiply`：背景颜色乘上血迹A的颜色，再乘上B的颜色，交换A和B得到同样的理想结果。血迹将地面染暗；透明边缘和淡出时，原生Shader会将乘数向白色1还原，因此透明区域不改变背景。

材质对应`_Blend=3`、`_SrcBlend=2`、`_DstBlend=0`，并开启`_ALPHAMODULATE_ON`。深度写入继续关闭。Multiply和3厘米间距对照均未解决实际闪烁，当前间距已恢复4毫米；Multiply保留用于血迹染色，不记录为已确认的防闪烁修复。空中血滴保留原来的Alpha混合。

用户日志已确认64颗全部碰撞地面并生成64处血迹，隐藏`Blood Ground Marks`后地面不再闪，说明问题来自血迹绘制。本次去除重叠颜色对先后顺序的依赖，不能仅凭这项对照认定所有闪烁都由排序引起；实际是否解决仍待Unity验证。

## 5. 在Unity验证

1. 退出Play，从Project重新打开[SampleScene](../../../../Assets/UnityDefaults/Scenes/SampleScene.unity)，确保玩家与敌人的`BloodHitEffect`都已有`Ground Blood Material`和`Wall Blood Material`，每次64颗，尺寸是0.08～0.14。之前临时取消的Collision应恢复勾选。
2. 从侧面观察双方互相命中：血液应主要向受击者远离攻击者的一侧飞，左右横斩带少量不同侧偏；空中血滴尺寸仍为0.08～0.14。
3. 从侧面或稍高视角观察受击者身后的落点：血滴应飞得更快，落点比之前分散；只有实际撞到表面的血滴留下血迹。当前血迹面片为0.4～0.7，透明留白会让可见图案稍小；连续命中后应能看到更多不同形状和旋转。
4. 一次命中产生密集血迹后，原地左右转动镜头，再让双方都留下血迹，观察地面与重叠血迹是否仍会闪。血迹应留在原位置；敌人消融隐藏后继续存在，约20秒内淡出，休息刷新后清空。
5. 格挡、无敌和挥空仍不应喷血或凭空生成血迹。贴地朝向、落点和最终观感以Unity实际运行反馈为准。
6. 让受击角色靠近带Collider、位于`Ground`或`Obstacle`层的墙面，再从能让血滴喷向墙的位置攻击。只有实际撞墙的血滴会留下墙面图案；正对墙面应能看到完整图案，斜看时应贴着墙，而不是一排伸出墙面的薄片。换两面朝向不同的墙，流痕都应朝下；连续命中检查墙面是否出现闪烁。地面仍使用已验证的面片路径，约20秒后两种血迹都淡出。

检查记录：通过方向计算、原扣血触发、脚本独立编译和场景/素材检查；代理没有运行Unity，实际视觉仍待用户验证。

可见性排查：用户确认关闭碰撞后仍看不到；运行日志显示实际发射18颗，材质、激活状态和出生点视口正常。随后仅在Main里将Start Size临时设为0.2，用户确认能看到血滴，说明此前尺寸过小是主要原因。随后已将脚本默认值与SampleScene双方配置统一改为0.08～0.14，移除临时日志，仍每次发射18颗。

用户进一步反馈血液朝攻击者、血迹不明显，本次已调整身后方向、延长寿命并放大血迹。方向计算、寿命的理论落地时间预算、脚本独立编译和材质引用检查已通过；实际喷溅方向、地面和墙面血迹是否可见仍待用户运行验证。

用户随后确认血迹已不再随镜头闪烁，并要求增加血迹数量、大小和飞行速度。本次调整为32颗、速度2.5～4.5、寿命1.1～1.45秒、血迹面片0.4～0.7，上限256处；配置核对和独立编译通过。新增参数的实际观感仍待用户验证。

用户继续反馈地面血迹较少、颜色偏淡，本次每次改为64颗，上限512处，地面材质加深红色、Alpha提高到1。独立编译和配置检查通过，最终密度和颜色等待用户在Unity验证。

后续统计由用户确认：实际发射64、累计碰撞64、地面生成和存活均为64，用户反馈数量已足够；闪烁则仍存在，隐藏地面血迹后消失。本次地面、墙面材质改为原生Multiply并清理临时统计。已通过独立编译、原生材质参数和混合顺序交换及淡出计算检查；最终闪烁修复状态等待用户验证。

用户确认Multiply仍闪，因此不能把透明混合顺序记为已确认原因。当前只将沿法线的位置间距临时改为3厘米；独立编译通过，等待用户重新进入Play，观察新血迹是否仍闪，以及是否明显悬空。

用户确认3厘米仍闪，并补充前几次不闪，后面血迹多了才闪。本次恢复4毫米间距，改用世界对齐的原生Billboard路径，保留密度和运动参数。独立编译通过，是否为Mesh绘制路径相关问题，以及地面、墙面朝向是否正确，均等待Unity运行反馈；没有证据将其归因于项目版本的已知引擎缺陷或资源上限。

2026-10-20用户对最新版本反馈“现在好了”，记录为当前场景密集血迹闪烁恢复。有效改动是从Mesh绘制路径切换到世界对齐的原生面片，深度间距已恢复原值；未额外验证大规模敌人性能或所有平台。

用户后续指出墙面正看不清、侧看像并排光栅且不贴紧。本次仅让墙面使用固定Quad网格，按法线旋转并关闭Mesh GPU Instancing，地面仍保留已验证的Billboard路径。独立编译和四向墙面的法线投影方向检查通过；原生旋转、正视显示和墙面密集稳定性仍待用户验证，不将此前地面恢复扩大为墙面也已验证。

2026-10-20用户进一步确认墙面“正面清楚、贴墙，连续命中也不闪”，记录为当前场景墙面显示、贴合和连续命中稳定性验证通过。最终保留地面Billboard加World、墙面Mesh加Quad并关闭Mesh GPU Instancing的配置；不扩展为所有平台或性能均已验证。
