# 敌人AI A5-2：攻击物理遮挡

前置：用户反馈A5-1绕墙测试正常。本批保留右手单段攻击、固定攻击方向及1.5秒等待，不增加AI状态。

2026-10-12按用户要求精简：删除导航点距离容差、近距离高度差限制，以及玩家离地时清除路径的判断。导航查询恢复A5-1的做法：在双方根物体附近1米内寻找导航点，按间隔计算完整路径。玩家普通跳跃时仍可使用脚下地面，不再因为超过0.3米就停止追击。当前不处理复杂高台和多层地图。

本批保留的功能是攻击物理遮挡。没有修改场景、导航资产或动画；独立编译与小范围检查不代替Unity中的真实射线、动画和命中验证。

## 先看本批方法怎样连接

```text
已有EnemyController.TryStartAttack
    → 原HasDirectNavigationPath：检查已烘焙的导航直线
    → 新增BattleManager.HasClearAttackPath(player)：检查双方身体之间有没有墙
    → 原TryLightAttack：开始右手攻击

已有BattleManager.OnTriggerEnter
    → 已有ActorManager.TryDamage（受击者）
        → 攻击者的BattleManager.HasClearAttackPath(受击者根物体)
        → 有墙：直接返回；没有墙：进入原伤害、格挡、弹反判断
```

这些箭头都是普通方法调用，没有新增事件。TryStartAttack由敌人的Update流程调用；OnTriggerEnter由Unity物理系统在碰撞体进入触发器时调用，不是TryStartAttack直接调用。

## 第一节：敌人出招前怎样检查墙

调用关系：EnemyController.TryStartAttack → 本敌人的BattleManager.HasClearAttackPath(player)。

源码：[TryStartAttack](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Controller/EnemyController.cs:283)、[HasClearAttackPath](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Manager/BattleManager.cs:69)。

TryStartAttack在原来的水平攻击距离、导航直线检查之后，再调用HasClearAttackPath。传入的player是玩家根物体；方法所属的BattleManager连接当前敌人，所以本次敌人是攻击者、玩家是目标。

HasClearAttackPath使用Physics.Linecast，在攻击者和目标身体之间检查碰撞体。双方根物体在脚下，所以两个端点都加Vector3.up，也就是向上1米，避免沿脚底检查时把地面算成墙。

当前检查Ground和Obstacle层，并忽略触发器。现有角色、武器和交互触发器不参与这条线的检查；地面和测试墙在Ground层，固定箱体和拉杆底座在Obstacle层。Obstacle是2026-10-12的补充，配置与重新烘焙步骤见[A5-1固定箱体与拉杆配置](敌人AI_A5-1_分节学习.md#固定箱体与拉杆补充配置2026-10-12)。

Linecast返回true表示检测到了遮挡，方法取反：没有遮挡返回true，敌人才继续调用TryLightAttack；有遮挡返回false，敌人不开始这一刀。

这次检查读取当前碰撞体，不是Bake后的导航地图。Play模式下移动墙，即使没有重新Bake，也会影响攻击遮挡；但导航路线不会因此自动更新。

## 第二节：已经挥刀后为什么还要检查一次

调用关系：BattleManager.OnTriggerEnter → 受击者ActorManager.TryDamage → 攻击者BattleManager.HasClearAttackPath(受击者根物体)。

源码：[TryDamage](C:/Users/yeyu/WorkBuddy/Worktrees/DarkSouls/main-8a58218a/Assets/Scripts/Manager/ActorManager.cs:153)，这里新增的调用仍使用第一节的HasClearAttackPath。

敌人开始挥刀后，玩家可能躲到墙后，或者墙在攻击期间移动到两人之间。即使剑的触发器穿墙碰到身体，TryDamage也要重新判断此时有没有墙。

注意调用对象：TryDamage属于受击者，但检查必须使用攻击者的BattleManager。目标参数是受击者自己的根物体，连线才是从攻击者身体指向受击者身体。

发现墙时，TryDamage在原伤害判断前直接返回，不扣血、不格挡、不弹反。没有墙时继续原来的五级伤害判断；攻击力、动画伤害窗口和伤害计算不重写。

命中检查放在玩家和敌人共用的TryDamage入口，因此玩家攻击敌人也受墙壁限制。已经开始的一刀不会因为玩家移动立即取消，只在实际命中时决定是否继续伤害流程。

## 代码看完后：Unity中怎样验证

单独验证本节身体遮挡不需要重新烘焙；当前箱体与拉杆的Obstacle导航配置则必须先按A5-1补充步骤重新Bake。先等Unity编译完成，确认Console没有新的编译错误。

1. 普通跳跃追击：在空地让玩家与敌人相距约4至6米，玩家跳跃时，敌人应继续追击，不因为玩家短暂离地就停住。保持距离大于2.5米，避免原来的近距离停止规则影响观察。
2. 原绕墙测试：沿用A5-1已经烘焙的测试墙，确认敌人仍能绕墙、近距离攻击、攻击后等待。
3. 真实墙壁阻止出招：在Play模式下将测试墙临时移动到近距离的两人之间，不重新Bake。即使旧导航地图认为可以直接通行，敌人也不能隔着真实墙壁开始攻击。本批没有动态避障，不要求敌人根据临时移动的墙重新绕路。
4. 挥刀过程的命中遮挡：先在空地让敌人出招，再在Play模式下将墙移动到两人之间。武器触发器即使穿到玩家身体，也不应扣血、格挡或弹反。玩家攻击敌人同样测试一次。必须实际发生武器与身体的重叠，才能确认命中检查；武器根本没碰到身体时，不能把它记为遮挡检查通过。

检查血量时查看双方StateManager的HP。遮挡物必须有启用的非触发碰撞体，Layer为Ground或Obstacle，并且实际穿过检测线；只有模型外观不能挡住Physics.Linecast。临时移动只在Play模式操作，不保存这些设置。非Play模式修改固定障碍后，仍须重新Bake再验证寻路。

边界：这里只检查双方身体之间的一条线，不模拟完整刀刃轨迹，也不检测Ground和Obstacle以外的实体障碍。箱体改为Obstacle后可以参与检查，但它低于双方脚下上方1米的检测线时，仍不会挡住这条线；不能把参与导航烘焙等同于阻止所有隔箱攻击。连线端点在障碍内部等特殊几何情况也不保证正确，等出现具体需求再扩展。导航检查和攻击遮挡都不是视野检测。

API参考：[Unity Physics.Linecast](https://docs.unity3d.com/6000.4/Documentation/ScriptReference/Physics.Linecast.html)。导航基础与原配置步骤见[A5-1分节学习](敌人AI_A5-1_分节学习.md)。
