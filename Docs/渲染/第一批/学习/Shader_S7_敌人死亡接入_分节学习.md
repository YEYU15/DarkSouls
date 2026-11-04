# S7：敌人死亡后播放消融

这次把已经验证的正式效果接入SampleScene中的真实敌人。Shader和火星算法沿用正式版本，新增内容集中在一个死亡协程。

## 1. 先看调用顺序

```text
敌人受到致命伤害 → ActorManager.Die
  → 原有死亡动画、关闭操作和死亡标记
  → EnemyDeathDissolve.PlayAfterDeath
    → StartCoroutine启动DissolveAfterAnimation
      → 等基础层Die动画播放完
      → 停止敌人控制、冻结刚体、关闭碰撞
      → CharacterDissolve.PlayDissolve
      → 等消融进度达到1
      → 等火星的最长寿命过去
      → 隐藏EnemyHandle
```

这里只新增了[EnemyDeathDissolve.cs](../../../../Assets/Scripts/Effects/EnemyDeathDissolve.cs)。入口改动在[ActorManager.Die](../../../../Assets/Scripts/Manager/ActorManager.cs)：玩家仍然请求检查点复活；敌人挂有死亡效果组件时才调用它。

## 2. PlayAfterDeath怎样等待死亡动画

`PlayAfterDeath`由`ActorManager.Die`直接调用。它让Animator在离开镜头后仍更新，再用`StartCoroutine`启动`DissolveAfterAnimation`。

协程读取`animator.GetCurrentAnimatorStateInfo(0)`：0是基础动画层。只有状态名为`Die`，并且`normalizedTime >= 1`，才继续往下执行。

`normalizedTime`是动画播放比例，1表示完整播放一次。死亡触发器发出时，Animator可能还没从攻击切到死亡，所以必须同时检查状态名。当前Die没有退出过渡，播放完会保持最后姿势。

不满足条件时，`yield return null`让协程暂停到下一帧。它不会卡住游戏，也不会立刻执行下面的消融。

## 3. 动画结束后怎样播放和收尾

`DissolveAfterAnimation`先停用`EnemyController`，再把刚体设为运动学并关闭子物体碰撞体。这样尸体开始消融时不再移动，也不会挡住玩家或继续触发战斗检测。

接着调用已有的`CharacterDissolve.PlayDissolve()`。身体和装备按原来的3秒时长推进，`DissolveEmbers`继续从mesh1余烬窄带生成火星。这里没有重写消融或火星算法。

协程等待`DissolveAmount`到1后，再读取原生粒子模块的`startLifetime.constantMax`。当前最长寿命是1.8秒，等待这段时间是为了让最后出生的火星也能散去。最后才用`SetActive(false)`隐藏整个敌人。

动画、消融和这段等待都随游戏时间暂停；打开背包后不会继续倒计时。

## 4. 场景已经怎样配置

- [SampleScene](../../../../Assets/UnityDefaults/Scenes/SampleScene.unity)的`EnemyHandle`已有`CharacterDissolve`和`EnemyDeathDissolve`。死亡组件的Animator引用指向其`c2410out`模型。
- 原有11个启用的身体与装备渲染器已换为`Assets/Art/Materials/Effects`中的对应材质，并填入`Target Renderers`。每个敌人仍由`CharacterDissolve`创建自己的材质实例。
- 新子节点`Death Embers`已有`DissolveEmbers`，取样来源是本敌人的mesh1，使用正式火星材质。

休息、玩家死亡复活和读档沿用现有场景重载。重新加载后得到新的完整敌人，不保存尸体消融进度，也不在原尸体上手动恢复血量和AI。

## 5. 在Unity怎样验证

1. 退出Play，从Project重新打开SampleScene。若编辑器提示磁盘上的场景已修改，加载磁盘版本。通过原有开始或继续入口进入游戏。
2. 正常攻击敌人直到致命伤害。确认先完整播放死亡动画，再开始约3秒的消融；身体、装备和阴影一起消失，边缘出现火星。
3. 消融开始后走过尸体位置，应不再被它挡住。身体消失后剩余火星继续飘散，约1.8秒后`EnemyHandle`在Hierarchy中变为灰色。
4. 再次测试死亡时把镜头转开，过几秒转回来，敌人不应卡在等待动画的阶段。消融中打开背包暂停，关闭后应继续。
5. 在检查点休息，确认场景刷新后敌人完整出现，能巡逻和战斗，并且可以再次死亡消融。玩家死亡复活也应保留原流程。
6. 如需验证多个敌人，退出Play后复制整个`EnemyHandle`并挪开位置，再进入Play先击杀其中一个；另一个应保持完整。验证后删除临时副本。复制整个根物体才能让组件引用一起指向各自的模型、mesh1和粒子节点。

这次不要求调整Volume，也没有接入血液或命中停顿。

检查记录：[本批检查](../../../../.workbuddy/validation/shader-s7/RunChecks.ps1)已通过实际协程的调用顺序、场景绑定与脚本独立编译检查。Unity中的动画衔接、粒子显示、碰撞与刷新仍等待用户验证。
