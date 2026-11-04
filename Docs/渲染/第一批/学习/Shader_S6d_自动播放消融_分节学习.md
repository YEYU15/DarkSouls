# S6d：点击一次，自动播放消融

这次只把手动拖动进度改成自动推进。身体、装备、阴影继续使用已有Shader，火星继续使用S6c的边缘取样。

## 1. 点击播放后，代码怎样执行

源码：[S6d_DissolvePlayback.cs](../../../../Assets/ShaderLearning/Scripts/S6d_DissolvePlayback.cs)。

```text
点击“播放消融”
  → OnGUI调用PlayDissolve
  → PlayDissolve先调用ResetDissolve：进度归零，清空旧火星
  → isPlaying设为true
每帧Unity调用Update
  → 计算新进度，调用S5c2_DissolveGroup.SetDissolveAmount
  → 同时更新Inspector进度和所有角色材质
  → S6c的LateUpdate读取新进度，继续判断哪些位置可以生成火星
```

`Start`在所有`Awake`之后执行，取得S6a已经创建的粒子系统。`Start`、`Update`、`OnGUI`是Unity回调；`PlayDissolve`、`ResetDissolve`和`SetDissolveAmount`是代码直接调用的普通方法。

## 2. Update：按秒推进到1

只有`isPlaying`为true才推进：每帧增加`Time.deltaTime / duration`。默认duration为3秒，累计经过1.5秒时，进度约为0.5。

`Mathf.MoveTowards`让进度停在1，避免某帧时间较长时超过终点。[SetDissolveAmount](../../../../Assets/ShaderLearning/Scripts/S5c2_DissolveGroup.cs)立即写入材质，因此两个脚本的`Update`谁先执行都能得到本帧结果。

到1后，自动推进停止，S6c也停止生成新火星。这里不清空粒子，让已经飞出的火星继续按原来的寿命消散，最多再等约2秒。

## 3. 重置与重播

点击“重置”会调用`ResetDissolve`：停止推进、将进度设为0、调用`particles.Clear(true)`清空旧火星。`Clear`只清空粒子，不停止系统模拟，下一次仍能正常发射。

再次点击“播放消融”也先重置，所以播放途中也可以从头重播。按钮只负责调用方法，时间推进始终在`Update`中执行。

## 4. 在Unity中验证

1. 打开[S6d_C2410AutoDissolve场景](../../../../Assets/ShaderLearning/Scenes/S6d_C2410AutoDissolve.unity)，进入Play，在Game窗口操作。
2. 点击左上角“播放消融”：右侧角色约3秒内消失，身体、装备和阴影一起变化；mesh1余烬附近生成火星。左侧角色保持完整。
3. 角色消失后再等约2秒，确认旧火星自然消散，没有继续生成。
4. 点击“重置”：角色恢复完整，火星立即清空。播放到一半再次点击“播放消融”，也应从完整状态重新开始。
5. 选中右侧`S6d Right - Auto Dissolve`，在`S6d_DissolvePlayback`组件把Duration改为6，再点击播放，观察速度减半。

新场景已挂好脚本、绑定引用，并关闭出生位置预览。没有修改战斗死亡流程，也没有新增Shader公式。

检查记录：已通过独立Unity引用编译、实际源码离线播放检查和场景引用检查。用户于2026-10-20反馈“看懂了”“验证完了”，记录为学习理解与Unity验证完成；代理没有运行Unity，不补写逐项截图或性能结果。
