# S6b：从角色mesh1表面发射火星

这批继续手动调消融进度，新增“从哪里发射”和“什么时候发射”。复用S6a的火星Shader与配置，身体和装备仍统一消融，只有mesh1发射火星。

## 1. 先看调用顺序

```text
进入Play
  → S6a_SparkEmitter.Awake：创建并配置原生粒子系统
  → S6b_SurfaceSparks.Start：取得粒子系统，把发射源改成mesh1
每帧
  → S5c2_DissolveGroup.Update：把滑动条进度写到角色材质
  → S6b_SurfaceSparks.Update：读取同一进度，开关粒子发射
```

这三个方法都是Unity回调，两个`Update`没有互相调用，也不要求它们谁先执行；它们直接使用同一个组件保存的进度。

新增源码：[S6b_SurfaceSparks.cs](../../../../Assets/ShaderLearning/Scripts/S6b_SurfaceSparks.cs)。[S5c2脚本](../../../../Assets/ShaderLearning/Scripts/S5c2_DissolveGroup.cs)只增加只读属性`DissolveAmount`，返回原有滑动条的数值。旧材质写入流程不变。

## 2. Start：把圆锥换成蒙皮表面

场景中的`S6b Mesh1 Sparks`同时挂了S6a和S6b脚本。Unity先完成场景内的`Awake`，再进入`Start`，因此S6b可以取得S6a已经创建的Particle System。

`Start`先清掉初始化时可能产生的粒子，再设置：

```csharp
shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;
shape.skinnedMeshRenderer = sourceMesh;
shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;
```

`sourceMesh`已绑定右侧mesh1的SkinnedMeshRenderer。原生粒子系统从蒙皮后的三角形表面生成新粒子，不用我们每帧读取骨骼。`normalOffset`让出生点离表面稍远一点，`useMeshColors = false`保留S6a的寿命颜色。

角色模型`c2410out.fbx`已开启Read/Write，供运行时表面取样使用。这会为该模型保留CPU网格数据、增加内存占用，模型原有GUID和其他导入配置保留。

初速度让火星沿表面法线缓慢散开，`velocityOverLifetime`再加上世界向上的速度。S6a的World模拟空间继续生效：**出生点跟随身体动画，已经飞出的火星继续在世界空间运动**。

## 3. Update：只开关发射

`Update`读取`dissolveGroup.DissolveAmount`，再设置：

```csharp
emission.enabled = dissolveGroup.isActiveAndEnabled && amount > 0f && amount < 1f;
```

进度0：身体完整，不生成火星。进度在0与1之间：持续发射。进度1：身体消失，停止生成。把进度调回0也会停止生成。

这里只关闭Emission，已有粒子的模拟仍继续，最后按S6a的寿命渐变消失。停用S6b组件时，`OnDisable`也只关闭发射；停用统一进度组件时，身体按旧流程恢复，S6b的下一次`Update`关闭发射。

**本批从整个mesh1表面取样。Shader的clip只裁掉绘制的片元，没有删掉网格三角形，因此已经消融的位置仍可能产生火星。** 本批验证表面发射和进度联动，严格沿消融边缘发射留到下一小批。

## 4. 在Unity里验证

1. 保存当前场景，打开[独立练习场景](../../../../Assets/ShaderLearning/Scenes/S6b_C2410SurfaceSparks.unity)，进入Play。选中`S6b Right - Surface Sparks`，找到原有`S5c2_DissolveGroup`的滑动条。
2. 进度0时应没有火星。调到0.3或0.5并停留：右侧全身部分消融，mesh1附近持续出现火星；左侧对照不变。
3. 展开右侧角色，选中`S6b Mesh1 Sparks`。Play时应出现Particle System；Shape应为Skinned Mesh Renderer，绑定右侧mesh1。新粒子从身体表面出现，跟随待机姿势变化，不从世界原点或左侧角色发射。
4. 把进度调到1：身体消失，新火星停止生成，已有火星在最多约2秒内消失。调回0.5应再次发射；再调回0，也应停止并自然消散。
5. 在进度0.5时取消S6b组件勾选：停止生成，已有火星继续飘。重新勾选应恢复发射。结束时把角色进度恢复0，退出Play。

角色材质、火星材质和Profile均使用本批副本，原S5c2、S6a场景和已有学习注释保留。本批没有自动播放消融或接入敌人死亡。

检查记录：[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6b/RunChecks.ps1)已通过三个接入脚本一起进行的独立Unity引用编译，以及场景引用、材质迁移和发射条件离线检查。用户于2026-10-19反馈“测试了，没问题”，记录为Unity验证通过；代理未运行Unity粒子模拟，不补写逐项截图或性能结果。

参考：[Shape模块](https://docs.unity3d.com/6000.0/Documentation/Manual/PartSysShapeModule.html)、[Start的执行时机](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MonoBehaviour.Start.html)、[Emission.enabled](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.EmissionModule-enabled.html)、[Read/Write要求](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Mesh-isReadable.html)。
