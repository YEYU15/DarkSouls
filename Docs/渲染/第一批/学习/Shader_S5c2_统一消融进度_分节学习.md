# Shader S5c第二批：一个进度控制身体和装备

上一批只换了mesh1。这次给右侧人物当前启用的11个网格换上消融材质，再用一个C#滑动条同时控制它们。3个原本关闭的备用部件继续关闭。

## 1. 先看参数怎样传过去

源码：[S5c2_DissolveGroup.cs](../../../../Assets/ShaderLearning/Scripts/S5c2_DissolveGroup.cs)。挂在新场景右侧角色的根节点。

```text
进入Play，调整脚本上的Dissolve Amount
    → Unity每帧调用Update()
    → Update调用ApplyAmount(dissolveAmount)
    → ApplyAmount遍历8个材质，调用Material.SetFloat
    → 各材质的_DissolveAmount收到相同数值
    → 下一次绘制时，Shader用新数值计算消融
```

`Update`是Unity在Play期间调用的回调，`ApplyAmount`是我们在里面调用的普通方法。这里没有自动播放消融，进度由你手动调。

## 2. 最关键的一行

`ApplyAmount`中对每个材质执行：

```csharp
material.SetFloat("_DissolveAmount", amount);
```

`"_DissolveAmount"`必须与Shader中的变量名一致，`amount`是要传入的数值。比如传入`0.5`，效果就相当于把这些材质的消融进度都设为`0.5`。它只改这一个参数，不会替换各材质自己的颜色贴图。

场景中配置了8个独立消融材质。mesh1、mesh3、mesh4可以共用身体材质，mesh6、mesh7共用腿部材质，所以8个材质能覆盖11个网格。它们都继续使用S5b2 Shader。

本课直接修改这些学习材质，任何使用它们的对象都会一起变化，因此它们只分配给右侧人物。正式需要多个敌人各自消融时，再让每个敌人拥有自己的材质实例。

## 3. 关闭组件时为什么恢复

Unity在组件停用或退出Play等情况下调用`OnDisable()`，它执行：

```csharp
ApplyAmount(0f);
```

这样材质恢复完整状态。这里只把材质参数归零，不修改脚本滑动条的数值；重新启用组件后，`Update`会再次应用滑动条当前的值。

脚本没有`ExecuteAlways`，因此请在Play中调整脚本滑动条。材质和对象引用已经在场景里配好，不需要手动填写数组。

## 4. 怎么验证

1. 保存当前场景，打开[S5c2练习场景](../../../../Assets/ShaderLearning/Scenes/S5c2_C2410GroupDissolve.unity)，进入Play。
2. 选中Hierarchy中的`S5c2 Right - Group Dissolve`根节点，找到`S5c2_DissolveGroup`组件。
3. 调整**脚本上的**`Dissolve Amount`，不要逐个调整Project中的材质：`0`应完整显示，`0.5`应身体和装备一起部分消融，`1`应右侧当前启用的模型全部消失，左侧仍显示。
4. 把进度设为`0.5`，关闭这个脚本组件的勾选：右侧应恢复完整。重新勾选后，应再次应用`0.5`。
5. 需要查看数据时，再按前几课的方法检查阴影、相机深度和法线：进度`1`时右侧角色不应留下这些表面的数据，地面和左侧角色仍会保留。

各网格的UV不同，同一个进度不代表缺口会在部件之间无缝连接；本批先验证它们接受同一进度，并能在进度1时全部消失。

完成后把脚本进度恢复`0`，退出Play。静态资产核对、脚本离线行为检查和独立Unity引用编译通过；用户于2026-10-19确认脚本已挂载，并反馈“验证完了，没问题”，记录为Unity验证完成。原场景、原材质和已有Shader没有修改。

检查入口：[RunChecks.ps1](../../../../.workbuddy/validation/shader-s5c2/RunChecks.ps1)。API参考：[Material.SetFloat](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Material.SetFloat.html)、[OnDisable](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/MonoBehaviour.OnDisable.html)。
