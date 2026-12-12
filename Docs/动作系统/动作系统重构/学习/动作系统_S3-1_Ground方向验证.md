# S3-1：玩家Ground方向验证

> 后续反馈：用户表示修正后更顺眼，同意保留。旧Actor1Hand/Actor2Hands现已移入 `Assets/Art/Animator/Archive/`，内容和GUID未变；本篇保留S3-1初次接入时的修改说明。新素材尚未替换。

## 1. 本次新增了什么

本批新增3份玩家动画配置及各自的.meta，修改SampleScene中玩家的3处引用，未修改C#脚本。

| 文件 | 本次内容 |
| --- | --- |
| `Assets/Art/Animator/Player.controller` | 从Actor.controller复制。Ground横轴改为Right、纵轴改为Forward，保留全部旧动画、坐标、镜像、速度、转换和回调。 |
| `Assets/Art/Animator/Player1Hand.overrideController` | 从Actor1Hand复制，基础控制器改为Player。覆盖列表仍为空，单手直接使用Player的基础动画。 |
| `Assets/Art/Animator/Player2Hands.overrideController` | 从Actor2Hands复制，基础控制器改为Player；原11项双手动画覆盖完整保留。 |
| `Assets/UnityDefaults/Scenes/SampleScene.unity` | 玩家ActorManager的OneHand、TwoHands改为上述配置；玩家模型的初始Animator引用改为Player2Hands，保持原先初始使用双手覆盖的方式。 |

原Actor.controller和Actor1Hand/Actor2Hands保持不变，敌人继续使用原配置。本批只接入SampleScene中的玩家，其他场景中的玩家没有自动替换。

## 2. 为什么还要复制两份持握覆盖

WeaponManager通过ActorManager.ChangeDualHands切换Animator控制器。如果只替换玩家模型上的初始引用，初始化装备或切换持握时仍会使用ActorManager保存的旧覆盖，方向修正就会失效。

现在调用关系为：玩家切换持握 → WeaponManager.ChangeDualHands → ActorManager.ChangeDualHands → Player1Hand或Player2Hands → Player.controller。单手和双手因此共用修正后的Ground。

这是隔离玩家与敌人配置的必要接入，不新增控制代码或另一套状态逻辑。

## 3. 本次只改变方向对应关系

修改前Ground的位置x读取Forward、y读取Right；修改后x读取Right、y读取Forward。

| 方向 | 节点位置保持不变 | 修改后读取的参数 |
| --- | --- | --- |
| 前走 | (0,1) | Right=0，Forward=1 |
| 后走 | (0,-1) | Right=0，Forward=-1 |
| 右移 | (1,0) | Right=1，Forward=0 |
| 左移 | (-1,0) | Right=-1，Forward=0 |

旧镜像动作、左右播放速度差异和额外的斜向后跑节点仍然存在。这一轮先确认前后与横移不再错配；旧素材的姿态或脚滑不会仅因交换轴就全部消失。

## 4. 检查结果

- 将Player的名称和Ground两个轴引用还原后，文件与Actor逐字一致；状态、转换、事件回调和10个动画子节点没有其他差异。
- 两份玩家Override只改变资源名称和基础控制器GUID；单手空列表与双手11项覆盖均保留。
- SampleScene与修改前比较，仅玩家OneHand、TwoHands和模型初始控制器3处引用改变；原共享Actor引用保持不变。
- 原Actor控制器及两份旧Override均未修改，新资源分别使用独立GUID。

本批是配置修改，没有重新编译代码，也没有运行Unity。上述检查只能确认文件和引用正确，实际混合效果仍需运行验证。

## 5. 用户运行验证

在Unity完成导入后，用SampleScene中的玩家验证。先确认玩家ActorManager的OneHand、TwoHands显示Player1Hand、Player2Hands；查看混合树时打开 **Player.controller**，原Actor.controller仍保留原轴设置。

1. **非锁定行走和快跑**：角色应朝移动方向播放前行，而不是侧移动作。松开方向后回到待机。
2. **锁定四方向**：分别前进、后退、向左和向右。先确认前后与横移动作类别正确，再观察左右是否反向；若仍有左右问题，记录具体方向和持握状态。
3. **切换单手和双手**：各重复一次上述操作，确认切换持握没有恢复旧的方向错配。
4. **跳滚后回地面**：按○跳跃、×短按闪避，返回Ground后继续移动；确认仍可正常衔接。

这一轮通过后，再进行S3下一批：替换新待机和前走，检查角色重定向、剑盾姿态及脚滑，然后逐步换完整组八方向走跑。
