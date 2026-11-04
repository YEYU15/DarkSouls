# S6c：从余烬附近直接生成火星

本批仍只处理mesh1。当前场景使用`S6a_SparkEmitter`配置粒子外观，使用新增的`S6c_EdgeSparks`筛选并直接生成火星。

## 1. 先看调用顺序

```text
S6a.Awake：创建并配置粒子系统
  → S6c_EdgeSparks.Start：关闭自动发射，读取mesh1的三角形与UV
每帧动画更新后，Unity调用LateUpdate
  → BakeMesh取得当前姿势的位置和法线
  → TryEmitSample选一个三角形内的候选点，读取它的UV和噪声
  → 符合余烬窄带条件时，调用ParticleSystem.Emit生成一颗
```

源码：[S6c_EdgeSparks.cs](../../../../Assets/ShaderLearning/Scripts/S6c_EdgeSparks.cs)。`Start`、`LateUpdate`是Unity回调，`TryEmitSample`是我们在`LateUpdate`里调用的普通方法。Shader继续负责绘制，C#只决定是否生成粒子及它的出生位置。

## 2. LateUpdate：读取当前蒙皮姿势

`Start`读取三角形索引和第一组UV，这些数据不随骨骼动画改变。运行时，`LateUpdate`读取统一消融进度：0、1或统一进度组件停用时直接返回，不生成新粒子。

正常模式每秒尝试160个候选点，使用`Time.deltaTime`累计次数。需要取样时，`BakeMesh(bakedMesh, false)`取得当前姿势，复用列表接收顶点和法线；再从mesh1实际材质读取噪声、平铺、偏移和Edge Width。

`BakeMesh`会执行CPU蒙皮，本批只有一个网格。它的输出位置相对mesh1，之后再转到世界空间，不提前乘缩放。

## 3. TryEmitSample：同一个点的位置与UV

先随机选一个三角形，它有a、b、c三个顶点。随机数u、v满足`u+v≤1`，令`w=1-u-v`，于是三个权重非负、合计为1。

```text
候选点UV = UV[a]×w + UV[b]×u + UV[c]×v
候选点位置 = 位置[a]×w + 位置[b]×u + 位置[c]×v
```

两者使用同一组权重，表示三角形里的同一个点。UV继续乘材质平铺并加偏移，读取[本批噪声](../../../../Assets/ShaderLearning/Textures/S6c_DissolveNoise.png)，然后使用和[角色Shader](../../../../Assets/ShaderLearning/Shaders/S5b2_DepthNormalsDissolve.shader)相同的条件：

```text
threshold = lerp(-0.01, 1.01, amount)
distance = noise - threshold
只有 0 ≤ distance < Edge Width 才生成
```

通过后才把位置和法线转到世界空间，调用`particles.Emit(parameters, 1)`。Shape与自动Emission都关闭，不会再经过原生贴图筛选。火星的颜色、大小、寿命和后续运动继续由S6a配置的模块处理。

噪声副本开启Read/Write、关闭Mip Map，保留线性、双线性和Repeat设置，让CPU与GPU读取同一分辨率数据。当前角色保持单位缩放；三角形等概率选择，细分更密的区域可能更密集。当前候选取样和CPU读取不能视作GPU逐像素验证。

## 4. 用出生位置预览验证

1. 保存当前工作，打开[S6c场景](../../../../Assets/ShaderLearning/Scenes/S6c_C2410EdgeSparks.unity)，进入Play。选中`S6c Right - Edge Sparks`，把统一消融进度设为约0.5。
2. 选中它下面的`S6c Mesh1 Edge Sparks`，应只有S6a和新的S6c脚本。正常模式下，新火星从余烬附近出现，然后向外、向上飘；已经飘远的旧火星不代表出生位置错误。
3. 在`S6c_EdgeSparks`组件上勾选 **Preview Birth Positions**。这会取消粒子移动，把寿命缩为0.15秒，并把尝试速率提高到1600，便于观察出生位置。勾选后等待约2秒让之前飞出的火星消失，再看新亮点；当前姿势仍会随待机动画变化。
4. 固定进度，观察亮点是否集中在mesh1余烬窄带；再缓慢改变进度，新的点应随窄带移动。若动画干扰判断，可暂时取消右侧角色Animator的勾选，观察固定姿势，结束时重新勾选。
5. 取消Preview Birth Positions，恢复飘散。进度0或1应停止生成，已有粒子自然消失。停用新的S6c组件也只停止生成，不会恢复整面发射。

结束时取消预览、恢复Animator、进度归零并退出Play。原来的`S6c_EdgeSparkMask.cs`和用户已有注释保留，但当前场景已经移除旧遮罩与S6b自动发射组件。

检查记录：用户于2026-10-19确认直接发射版本有火星，出生位置预览“大致沿着余烬窄带”，记录为发射恢复和边缘位置初步验证通过。独立Unity引用编译、三角形权重、窄带边界、场景引用和材质检查通过；代理没有运行Unity，不据此声明完整视觉验证通过。

参考：[BakeMesh](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/SkinnedMeshRenderer.BakeMesh.html)、[Emit](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.Emit.html)。