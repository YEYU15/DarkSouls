# S6a：先画出独立火星

这批只学火星怎样运动、变色和绘制。先打开[练习场景](../../../../Assets/ShaderLearning/Scenes/S6a_SparkParticles.unity)，阅读时保持未进入Play。

## 1. 谁负责什么

```text
Unity进入Play，调用S6a_SparkEmitter.Awake()
    → 添加并配置Particle System，分配S6a材质，调用Play()
    → Unity粒子系统按寿命更新位置、颜色和Alpha
    → 粒子渲染器提交面片的位置、UV和顶点颜色
    → GPU执行vert → 光栅化 → frag → 混合到背景
```

源码：[粒子配置脚本](../../../../Assets/ShaderLearning/Scripts/S6a_SparkEmitter.cs)、[火星Shader](../../../../Assets/ShaderLearning/Shaders/S6a_Spark.shader)。`Awake`是Unity回调；`vert`和`frag`是GPU阶段入口，C#没有直接调用它们。

脚本已挂在`S6a Sparks`上，材质也已分配。**Particle System和Renderer在Play时才添加**，退出Play后消失；未进入Play时只有脚本组件属于正常情况。

## 2. 从Awake到顶点颜色

`Awake`先停止刚创建的粒子系统，再配置发射、寿命和颜色，最后调用`particles.Play()`。每秒发射14颗，存活1.2～2秒；节点X旋转为-90度，使圆锥朝上，负重力让它们轻微上浮。

`gradient.SetKeys(...)`定义颜色如何随寿命变化：浅黄→橙色→暗红。Alpha从1降到0。这里的时间0是出生，1是寿命结束，例如存活2秒的粒子在1秒时走到0.5。

`colorOverLifetime.color`把渐变交给粒子系统。之后由Unity计算每颗粒子的当前颜色，脚本不用每帧计算。`startColor`设为白色，让本课的颜色变化直接来自寿命渐变。

`SetActiveVertexStreams`要求渲染器提供Position、Color和UV。渲染器使用朝向相机的面片（Billboard），Shader的`Attributes.color : COLOR`收到粒子的当前颜色和Alpha；`vert`通过`output.color = input.color`继续传给片元阶段。

## 3. 从frag到屏幕亮点

`frag`用UV计算柔边圆形，这次不需要火星贴图：

```hlsl
float2 centeredUV = input.uv * 2.0 - 1.0;
half mask = saturate(1.0 - dot(centeredUV, centeredUV));
mask *= mask;
```

UV中心`(0.5, 0.5)`变成`(0, 0)`，mask为1；离中心越远，mask越小，圆周外为0。它让方形面片只显示中间的柔边亮点。

输出RGB是“粒子颜色×材质Tint×Intensity”；输出Alpha是“mask×粒子Alpha×Tint的Alpha”。因此同一颗火星既有柔边，也会随寿命淡出。

`frag`返回后，`Blend SrcAlpha One`让GPU执行：**新颜色＝火星RGB×火星Alpha＋背景RGB**。Alpha在这里乘一次，Shader返回前不用再乘。`ZWrite Off`关闭深度写入，默认深度测试仍保留。这里增加的亮度也不会让场景里的其他物体接受照明。

## 4. 在Unity里验证

1. 保存当前场景，打开`S6a_SparkParticles`，进入Play，观察Game窗口。应有少量柔边火星从下方向外、向上飘动，逐渐变暗并消失；Console不应出现本课脚本或Shader错误。
2. 选中`S6a Sparks`，展开Play期间出现的**Color over Lifetime**。暂时取消勾选：火星应失去寿命变色和淡出，直到寿命结束时直接消失。重新勾选恢复。
3. 打开[S6a材质](../../../../Assets/ShaderLearning/Materials/S6a_Spark.mat)，把Intensity从4改为0：火星应不可见；改回4恢复。把Tint的Alpha改为0也应不可见，之后恢复1。材质资产的修改会保留，请手动恢复。
4. 默认Bloom Intensity为0。可在[S6a Profile](../../../../Assets/ShaderLearning/Settings/S6a_PostProcessing.asset)里把Bloom Intensity改为0.35，比较额外光晕，再恢复0。柔边亮点来自本课Shader，向外扩散的光晕来自Bloom。

退出Play后，运行时添加的粒子组件会被Unity移除。这批不连接角色消融边缘或死亡流程。

检查记录：[RunChecks.ps1](../../../../.workbuddy/validation/shader-s6a/RunChecks.ps1)已通过脚本独立Unity引用编译，以及场景挂载、材质引用、顶点流、柔边轮廓和颜色淡出检查。用户于2026-10-19明确反馈“S6a已经看懂且验证了”，记录为学习理解与Unity验证完成。代理没有运行Unity或编译Shader；未据此补写截图或性能检查结果。

API参考：[粒子顶点流](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystemRenderer.SetActiveVertexStreams.html)、[寿命颜色](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/ParticleSystem.ColorOverLifetimeModule-color.html)、[Blend](https://docs.unity3d.com/6000.0/Documentation/Manual/SL-Blend.html)。
