# 敌人AI A3：接入准备与规则确认

> 2026-10-11更新：本文§1–3保留2026-10-10的只读准备记录，其中“缺项”和“候选”描述当时状态。A3代码现已接入，实际实现、检查和待用户验证内容见[阶段任务§15](敌人AI_阶段开发任务.md#15-a3单次攻击与等待记录)与[A3分节学习](../学习/敌人AI_A3_分节学习.md)。场景保存文件未修改，武器数据与初始碰撞体在运行时由EnemyController.Start设置。

2026-10-10：按用户要求由子agent并行只读核对。父agent同时拆分PlayerController；两个任务没有并行修改控制器。本文记录准备结果，不表示A3规则已经确认或代码已经实现。没有操作Unity。

## 1. 已有资源与调用流程

- 敌人EnemyHandle/c2410out使用现有Actor.controller，第一段右手Attack1HandARight已经存在并带AttackTagR，见[Actor.controller](../../../../Assets/Art/Animator/Actor.controller:409)。
- 动画已登记WeaponEnable、WeaponDisable和ResetTrigger事件，见[攻击动画导入配置](<../../../../Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx.meta:496>)，不必先复制一套攻击动画。
- 现有伤害流程可以复用：WeaponManager.WeaponEnable开启攻击手碰撞体 → 受击方BattleManager.OnTriggerEnter → ActorManager.TryDamage → HitOrDie → StateManager.ChangeHP。可查看[WeaponEnable](../../../../Assets/Scripts/Manager/WeaponManager.cs:284)和[伤害入口](../../../../Assets/Scripts/Manager/BattleManager.cs:63)。这不是“设置RB就已经扣血”。

## 2. 接入前的实际缺项

### 敌人武器数据与初始碰撞体

保存的SampleScene中，敌人右手WeaponHandleRight/mesh9已有武器标签、层和触发器碰撞体，但没有WeaponData。GameManager.Start只从玩家WeaponManager取得背包并初始化玩家装备，不会自动给敌人补数据。

因此CanAttackWithHand会拒绝攻击，TryDamage也会拒绝没有武器数据的来源。最小候选是为现有敌人右手武器补WeaponData与确认的攻击力，不创建敌人背包或另写装备工厂。

同时必须检查并关闭初始伤害碰撞体，再由动画事件开启。当前保存的该碰撞体仍启用，不能直接补上伤害数据后让敌人站着碰到玩家也扣血。配置位置由子agent核对于[场景模型](../../../../Assets/UnityDefaults/Scenes/SampleScene.unity:14682)及[碰撞体](../../../../Assets/UnityDefaults/Scenes/SampleScene.unity:17862)。本批没有修改这些配置。

### 攻击判定方向与视觉朝向

[BattleManager.OnTriggerEnter](../../../../Assets/Scripts/Manager/BattleManager.cs:73)把攻击方设为角色根物体，CalculateAttackValid使用这个物体的forward；追击时ActorController.UpdateModelRotation主要转动PlayerModel。两个朝向可能不一致，存在视觉挥中但方向检查拒绝伤害的风险。

A3需选择并统一实际攻击方向，不能只让动画播放。调整时同时检查玩家命中和弹反规则，不提前在这次纯控制器拆分中修改伤害判定。

### 共用轻攻击执行入口

玩家轻攻击现在位于PlayerController.UpdateCombatActions。后续可把“武器校验、设置L1R0、触发Attack”提取成ActorController的共用方法，由玩家和敌人分别调用。方法名称和最终边界待接入时确定，不新增一套敌人伤害系统，也不让敌人执行整个玩家战斗输入方法。

## 3. A3候选实施范围

- A3-1：在正常Ground状态、有效目标进入确认距离、右手有武器时提交一次攻击；当前攻击或过渡期间不重复提交，沿已有动画窗口真实命中扣血。
- A3-2：攻击完成后经过确认的恢复间隔，再重新判断目标和距离。使用随游戏暂停停止的时间，不保留受击或暂停期间的旧攻击请求。

控制器拆分第二批已将敌人追击判断迁入EnemyController，尚未接入攻击。先验证两批控制器迁移，再按确认的A3规则接入共用攻击执行与敌人出招；本文记录的武器数据、伤害碰撞体和朝向缺项没有在拆分时修改。

## 4. 2026-10-11已确认并接入的规则

1. 使用现有第一段右手单手攻击，不自动连段，不新建动画。
2. 默认水平攻击距离2米，与当前停止距离相同；发现和丢失仍用原三维距离。
3. 读取现有Sword数据库攻击力，不另设敌人伤害常量；最终GetAtk沿用武器攻击力加角色基础攻击力。
4. 出招时根物体和模型一起面向玩家；前摇、挥刀及动画后摇保持方向，玩家离开也不取消当前挥刀。
5. Animator退出攻击时再额外等待1.5秒，不从提交Attack时计时；打开背包暂停游戏也暂停等待。
6. 当前批次不向缺失、停用或已死亡的玩家提交新攻击。中断攻击后从退出通知开始等待，并继续服从Ground及既有行动限制；完整受击、弹反、处决恢复与目标生命周期留A4讨论。

2026-10-10的准备仅做只读核对；2026-10-11按上述规则交付了A3代码。独立编译与少量离线状态检查通过，但没有运行Unity，尚不登记为A3全部验收完成。
