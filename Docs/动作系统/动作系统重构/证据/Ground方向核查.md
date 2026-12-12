# Ground方向与命名核查

核查日期：2026-11-04。用户提出可能只是以前命名不准确，因此本次沿输入、参数、节点引用和FBX数据核对，没有修改控制脚本或动画配置，也没有运行Unity。

## 1. 结论

现有证据支持Ground参数轴与节点布局不一致，不能仅靠修改动画名称解决。代码中的Forward、Right按实际含义使用；旧动画源文件也确实分别包含前后和横向运动。

最适合开始的修改是：在玩家试用配置中，把Ground的横轴参数改为Right、纵轴参数改为Forward，保留旧动画作方向对照。这样只需调整混合树的两个参数引用，不交换控制代码中的变量，也不修改全局Animator参数名称。

## 2. 输入和控制代码没有交换方向

| 位置 | 实际行为 |
| --- | --- |
| `Assets/Scripts/Input/KeyboardInput.cs` | 前后按键计算targetDirectionForward，左右按键计算targetDirectionRight。 |
| `Assets/Scripts/Input/PSInput.cs` | AxisY写前后，AxisX写左右；SampleScene绑定PSLSVertical和PSLSHorizontal。InputManager配置分别为纵轴axis=1、横轴axis=0，纵轴单独反转符号。 |
| `Assets/Scripts/Input/UserInputInterface.cs` 的CalculateDirectionMagVec | 前后分量乘transform.forward，左右分量乘transform.right；没有互换。 |
| `Assets/Scripts/Input/InputManager.cs` 的CopyActiveInput | 直接复制DirectionForward、DirectionRight和DirectionVector，没有交换。 |
| `Assets/Scripts/Controller/ActorController.cs` 的UpdateAnimatorMovement | 非锁定时Forward写移动幅度、Right写0；锁定时本地z写Forward、本地x写Right。只有平滑和速度倍率，不会交换方向。 |

非锁定移动时模型会朝移动方向旋转，因此动画应使用前行动作；即使按横向方向键，动画参数也是Forward增加、Right保持0。锁定移动时模型面向目标，才需要前后左右的不同移动动画。

## 3. 混合树实际选到了哪里

文件：`Assets/Art/Animator/Actor.controller`，Ground混合树fileID：7877826919108529379。

当前配置是 `m_BlendParameter: Forward`、`m_BlendParameterY: Right`，即节点位置的x取Forward，y取Right。

| 稳定后的典型输入 | 参数值Forward/Right | 当前对应节点 | 预期动作 |
| --- | --- | --- | --- |
| 非锁定普通移动，或锁定向前走 | 1 / 0 | (1,0)的StrafeWalkRight | 前走 |
| 锁定向右走 | 0 / 1 | (0,1)的WalkForward | 右侧移 |
| 锁定向后走 | -1 / 0 | (-1,0)的镜像StrafeWalkRight | 后走 |
| 锁定向左走 | 0 / -1 | (0,-1)的WalkBack | 左侧移 |

表格按参数趋于目标值、普通移动倍率为1说明，不把平滑过程当作每帧立即到达目标。SampleScene的RunSpeedMultiplier为2，快跑节点同样存在轴对应问题。

SampleScene的玩家PlayerController指向PlayerModel fileID 1825415114；ActorManager的OneHand和TwoHands对应现有持握覆盖控制器。`Actor1Hand.overrideController` 的m_Clips为空，直接使用基础动画，不能补偿这处方向错位。`Actor2Hands.overrideController`虽然会换片段，但仍使用同一棵树的参数和坐标。

## 4. 进一步核对动画本体

按Ground中的GUID定位实际FBX，而不是只读节点显示名：

| Ground节点 | GUID | 文件与导入剪辑名 |
| --- | --- | --- |
| (0,1) | 06ecddf80773d7047b67421c49f71b44 | `Assets/Art/Models/YBot/SwordAndShield/sword and shield walk.fbx`；剪辑WalkForward |
| (1,0) | 64e114b258e0f374b9a9bee15fecfa49 | `Assets/Art/Models/YBot/SwordAndShield/sword and shield strafe.fbx`；剪辑StrafeWalkRight |

两个FBX均为二进制7400。读取GlobalSettings确认其坐标轴配置一致：UpAxis=1、FrontAxis=2、CoordAxis=0，即Y竖向、Z前后、X横向。沿Connections查找mixamorig:Hips的Lcl Translation动画曲线，得到原始曲线首尾差：

| 文件 | X变化 | Z变化 | 能够支持的判断 |
| --- | ---: | ---: | --- |
| walk.fbx | 约0.0027 | 约158.4169 | 主要沿前后轴运动 |
| strafe.fbx | 约-133.6613 | 约-0.0013 | 主要沿横向轴运动 |

这些数值使用FBX源单位，不是游戏中角色的米数或Unity最终根运动。它们说明两个源文件不是把“前走”和“横移”的名字互相写反了。不能仅凭原始X为负就认定StrafeWalkRight应该改名为Left：Unity坐标转换、Humanoid重定向和身体朝向仍需要播放确认。

两份.meta的orientationOffsetY均为0，没有人为填写90度的朝向偏移；walk保留原朝向，strafe使用身体朝向计算。未在Unity采样重定向后的姿态，因此不声称所有命名、左右符号或脚步表现均已验证正确。

## 5. 建议从哪里开始

1. 从现有Actor配置复制玩家试用配置，保留当前转换和回调，避免直接影响共用控制器的敌人。
2. 暂时保留旧片段，只将Ground横轴设为Right、纵轴设为Forward。用户运行非锁定前行和锁定四方向移动，确认前后/横移对应关系；左右具体符号以播放结果为准。
3. 方向基准确认后，替换新待机和新前走，检查实际角色、剑盾、循环及脚滑。
4. 再按[S3计划](../开发/动作系统_S3_Ground替换计划.md)完成八方向走跑、移除镜像复用，并接入双手覆盖。

本次完成的是核查与起点选择，没有执行上述配置修改。
