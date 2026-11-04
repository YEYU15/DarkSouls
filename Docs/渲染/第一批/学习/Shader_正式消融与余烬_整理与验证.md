# 正式消融与余烬：整理和验证

这次先把已验证的逻辑整理成正式代码，真实敌人的死亡接入放在下一步。原Learning文件和用户注释保留；新文件去掉阶段编号，并迁入仍然适用的讲解注释。

学习源码现集中在`Assets/ShaderLearning/Scripts`和`Assets/ShaderLearning/Shaders`，仍由Unity导入；正式组件在`Assets/Scripts/Effects`，正式Shader在`Assets/Shaders/Effects`。

## 1. 现在看哪些文件

| 正式文件 | 合并的职责 |
| --- | --- |
| [CharacterDissolve.cs](../../../../Assets/Scripts/Effects/CharacterDissolve.cs) | 原统一进度和自动播放；新增每个角色自己的材质实例 |
| [DissolveEmbers.cs](../../../../Assets/Scripts/Effects/DissolveEmbers.cs) | 原粒子创建、外观与运动配置、蒙皮边缘取样和Emit |
| [CharacterDissolve.shader](../../../../Assets/Shaders/Effects/CharacterDissolve.shader) | 原角色消融、余烬、主光照、阴影和深度法线三个Pass |
| [EmberParticle.shader](../../../../Assets/Shaders/Effects/EmberParticle.shader) | 原炭屑图集采样、顶点颜色相乘与预乘Alpha混合 |

预览按钮单独放在[DissolvePreviewControls.cs](../../../../Assets/Scripts/Effects/Preview/DissolvePreviewControls.cs)，正式角色效果没有屏幕按钮。所有正式运行组件、材质、Shader、纹理、预览动画和Profile都使用新的命名与GUID，不引用Learning中的资产。

## 2. 合并后的调用顺序

```text
CharacterDissolve.Awake
  → CreateMaterialInstances：复制材质并绑定到当前角色
  → ApplyAmount：写入初始进度
DissolveEmbers.Awake
  → ConfigureAppearance：配置尺寸、颜色、图集、渲染器
  → ConfigureMotion：配置上升速度和Noise
  → 准备三角形、UV和临时网格
DissolveEmbers.OnEnable → particles.Play：开始模拟，此时尚未生成粒子
点击预览按钮 → PlayDissolve → ResetDissolve → 进度归零并ClearParticles
每帧：CharacterDissolve.Update推进并写入材质
  → 动画更新后的DissolveEmbers.LateUpdate
  → TryEmitSample按原来的余烬条件生成粒子
```

`Awake`、`OnEnable`、`Update`、`LateUpdate`是Unity回调；箭头后的配置、播放和取样方法由代码直接调用。两个组件不再通过执行顺序反复覆盖配置，原来的最终参数在同一组件中一次设置。

`PlayDissolve`仍从0开始，默认3秒到1；正常结束保留剩余火星自然消散。`ResetDissolve`恢复完整角色并清空火星。`SetDissolveAmount`可以直接设置进度。

## 3. 为什么材质要复制

两个角色可以在Project中引用相同的材质资产，但运行时必须各用各的实例。

`CreateMaterialInstances`按原材质创建副本；同一个角色的身体部位仍可共享一份副本，不同角色的副本互不共享。`ApplyAmount`只修改副本，不写回资产。组件销毁时恢复原材质并释放自己创建的副本。

余烬脚本读取`sourceMesh.sharedMaterial`时，取得的是已经绑定给该角色的实例，因此噪声、平铺和边缘宽度继续与这个角色的Shader一致。

## 4. 注释保留了什么

- Shader中的坐标与矩阵、三个Pass的职责、深度为何不通过return返回等讲解已迁入。
- 粒子中的随机取色与寿命颜色相乘、图集UV来源、预乘Alpha、三角形权重与位置/UV对应关系等讲解已迁入。
- 去掉“S几新增”前缀，旧类名改为当前类名。原圆锥发射和圆点Shader等已被新版替代的实验内容，仍在原Learning文件中。
- 修正了明确不准确的注释：`Noise.damping`按频率补偿强度，矩阵乘积按列向量写为`P × V × M`。当前角色Shader仍只计算已有主光照，移除了“已计算附加光”的误述；这些都是注释修正，没有改Shader计算。

## 5. 在Unity验证正式版本

1. 从Project打开[DissolveEffectPreview场景](../../../../Assets/Scenes/Previews/DissolveEffectPreview.unity)，进入Play。左右角色现在都使用正式效果。
2. 点击“播放左侧”：左侧消融并生成火星，右侧应保持完整。
3. 在左侧尚未结束时点击“播放右侧”，观察两侧按各自开始时间独立播放。
4. 点击“重置两侧”：两侧恢复，已有火星清空；再次播放仍可用。消融到1后，身体、装备和阴影消失，剩余火星约2秒内消散。
5. 右侧角色只有`CharacterDissolve`控制进度，火星子节点只有`DissolveEmbers`。尺寸范围和候选次数都在`DissolveEmbers`中；正式版本已移除出生位置预览开关，初始化参数在退出Play后修改，再重新进入Play。
6. 退出Play，检查正式材质的Dissolve Amount仍为0，旧学习场景和正式SampleScene仍保留原有配置。

正式材质位于`Assets/Art/Materials/Effects`，噪声和图集位于`Assets/Art/Textures/Effects`。当前沿用单位缩放、mesh1发射、每秒640个候选点、0.07～0.17的面片尺寸与240颗上限。预览Profile沿用原生Bloom强度0.12，正式战斗场景的Volume调整已单独列入后续阶段。

检查记录：已通过实际角色源码的离线行为检查、正式组件独立Unity引用编译和资产检查，并核对Shader计算、注释迁移与旧文件保留。用户随后反馈“验证完了”，记录为正式版本Unity验证完成；代理没有运行Unity，不补写逐项截图或性能检查结果。
