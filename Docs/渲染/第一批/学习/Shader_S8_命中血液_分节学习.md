# S8：实际命中后喷血

后续已按反馈调整方向、缩小尺寸并加入16种地面血迹，当前变化见[S8b补充教程](Shader_S8b_喷溅方向与地面血迹_分节学习.md)。下文保留S8初版的学习流程。

这次把血液外观、喷溅运动和扣血触发一起接入。使用原生URP粒子Shader，没有新增手写Shader。

## 1. 本次新增了什么

- **新增功能**：玩家和敌人实际扣血后喷出一次血滴，血滴向外散开、下落并淡出；致命伤害也会触发。
- **新增脚本与素材**：`BloodHitEffect`负责配置和播放血液粒子，新增透明血滴图集与材质，使用原生URP粒子Shader。
- **修改已有入口**：`BattleManager`传递近似命中位置和方向，`ActorManager.HitOrDie`在确认扣血后调用血液效果。
- **调整死亡收尾**：`EnemyDeathDissolve`明确读取火星的寿命，避免误取新增血液粒子的寿命。

## 2. 先看调用顺序

```text
角色初始化 → BloodHitEffect.Awake → ConfigureParticles
  → 准备好粒子，但不喷血

武器进入身体触发器 → BattleManager.OnTriggerEnter
  → 计算近似命中位置和打击方向
  → ActorManager.TryDamage沿用原有伤害判定
    → HitOrDie扣血
      → 确实掉血时调用BloodHitEffect.Play
        → 移动粒子节点、调整喷溅方向、一次Emit
      → 原有受击或死亡流程
```

先看[BloodHitEffect.cs](../../../../Assets/Scripts/Effects/BloodHitEffect.cs)，再看[BattleManager.OnTriggerEnter](../../../../Assets/Scripts/Manager/BattleManager.cs)和[ActorManager.HitOrDie](../../../../Assets/Scripts/Manager/ActorManager.cs)中的新增接入。

## 3. Awake准备哪些外观和运动

Unity调用`Awake`创建`Blood Spray`子节点，接着直接调用`ConfigureParticles`。

原生粒子使用世界空间、随机速度和寿命、向下重力、锥形散布以及寿命末尾淡出。每颗血滴从2×2透明图集中随机选一格，Renderer按速度轻微拉伸，表现有粗细差异的短促喷溅。

材质是[BloodDroplet.mat](../../../../Assets/Art/Materials/Effects/BloodDroplet.mat)，使用原生`Universal Render Pipeline/Particles/Unlit`和[血滴图集](../../../../Assets/Art/Textures/Effects/BloodDropletAtlas.png)。普通透明混合可以遮住部分背景，不开启发光；图集里的亮点是画出来的液体高光，并非实时计算的反射。

自动Emission关闭，所以初始化和挥空都不会喷血。粒子碰到Ground或Obstacle层就结束，不留下地面血迹。

## 4. 命中信息怎样传到扣血入口

`BattleManager.OnTriggerEnter`是Unity的触发器回调。确认碰到武器后，它用`defCollider.ClosestPoint(collider.bounds.center)`，取得身体触发器上最接近武器中心的位置。

这是近似命中位置；触发器没有`Collision`接触点，结果也不是蒙皮表面的精确交点。打击方向暂用“攻击者指向受击者”，没有追踪刀刃运动。

这两个`Vector3`和原来的武器、攻击有效性一起传给`TryDamage`，再传给`HitOrDie`。格挡、无敌、弹反和墙体遮挡沿用原判定，不在粒子脚本里再做一次。

`HitOrDie`先记住旧血量、执行扣血，再比较新旧血量。只有新血量更少，才调用本角色的`BloodHitEffect.Play`。这段调用在受击和死亡分支之前，所以普通伤害、致命伤害都会喷血，零伤害和已死敌人不会喷血。

## 5. Play为什么只移动粒子节点

`Play`收到世界位置和方向，用`Quaternion.LookRotation`让粒子节点的正Z轴朝向打击方向。原生Cone沿这个方向散布，再一次`Emit`默认18颗血滴。

移动的是`Blood Spray`，不会移动玩家或敌人。旧血滴使用世界空间，下一次命中移动发射节点时，旧血滴继续沿原轨迹下落。

敌人现在同时有血液和火星两套粒子。[EnemyDeathDissolve](../../../../Assets/Scripts/Effects/EnemyDeathDissolve.cs)已改为从`DissolveEmbers`节点读取火星寿命，避免误读血液寿命而过早隐藏剩余火星。

## 6. 在Unity验证

1. 退出Play，从Project重新打开[SampleScene](../../../../Assets/UnityDefaults/Scenes/SampleScene.unity)。玩家和敌人根物体都已有`BloodHitEffect`，材质已绑定。
2. 正常攻击敌人：实际扣血时出现一次短促血滴喷溅，挥空不喷血。走动中命中后，旧血滴应留在原来的世界位置，不跟角色一起平移。
3. 让敌人攻击玩家：普通扣血应喷血；举盾成功格挡、翻滚无敌帧、成功弹反和隔墙未造成伤害时不喷血。以HP实际变化为准，避免把时机没对上的操作当成无敌。
4. 致命一击应先喷血，再沿用死亡动画、消融和火星；火星应自然散去。休息刷新后，再次命中仍应正常喷血。
5. 血滴应有方向散布、短暂下落并淡出，不是持续红烟；碰地后没有永久血迹。若偏小或偏少，退出Play，在`BloodHitEffect`中调整`Start Size Range`或`Particles Per Hit`再测试，先不靠提高Bloom补强。

本批不加入命中停顿，也不改Volume。脚本检查与Unity实际显示分开记录；用户随后反馈“验证完了”，记录为S8的Unity验证完成，不补写逐项截图或性能数据。

图集通过内置imagegen生成并保留透明Alpha；生成描述见[提示词记录](../../../../.workbuddy/validation/shader-s8/BloodAtlasPrompt.txt)。
