# Animator配置核查

> 本文保留S0调研时的Actor.controller配置快照；S1已删除Jump/Fall→Roll并改用DodgeMoving选择后跳，当前行为见[实现说明](../学习/动作系统_S1_实现与验证.md)。原配置静态解析如下；顺序保留序列化顺序。exit=a/b表示是否启用退出时间/归一化退出时间；blend为配置值，默认固定时长，但Jump→Ground为归一化时长。Exit表示退出子状态机，不是退出游戏。

## 状态及转换

```text
STATE Stunned motion {fileID: -236268819287650220, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 1
 -> StunnedIdle [] exit=1/0.8928571 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnStunnedEnter 
STATE Attack1HandBLeft motion {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3} mirror 1
 -> Attack1HandCLeft [Attack=true & L1R0=true] exit=1/0.6846711 blend=0.3481195
 -> Exit [] exit=1/0.8369565 blend=0.25
MACHINE Attack
STATE Attack1HandARight motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3} mirror 0
 -> Attack1HandBRight [Attack=true & L1R0=false] exit=1/0.5534474 blend=0.16743189
 -> Exit [] exit=1/0.8333334 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnAttack1HandAEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnUpdate   OnUpdateMessages:   - OnAttack1HandAUpdate 
STATE Roll motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Sprinting Forward Roll.fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.78571427 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnRollEnter 
STATE StunnedIdle motion {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> Exit [] exit=1/0.875 blend=0.25
STATE Lock motion {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> LocalMotion [Lock=false] exit=0/0.664366 blend=0
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnExecuteEnter 
STATE Block motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield impact.fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.67391306 blend=0.099230826
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnBlockEnter 
STATE Idle motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield idle (4).fbx, type: 3} mirror 0
 -> Defense [Defense=true] exit=0/0.8972603 blend=0.08683753
MACHINE Base Layer
 Any -> Lock [Lock=true] exit=0/0.75 blend=0
 Any -> Block [Block=true] exit=0/0.70951194 blend=0.055151135
 Any -> OnHit [OnHit=true] exit=0/0.75000006 blend=0.013077021
 Any -> Die [Die=true] exit=0/0.75 blend=0.25
 Any -> Stunned [Stunned=true] exit=0/0.75 blend=0.25
STATE Die motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield death.fbx, type: 3} mirror 0
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnDieEnter 
MACHINE LocalMotion
STATE Jump motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Jump.fbx, type: 3} mirror 0
 -> Roll [IsGround=true & Forward<1.1] exit=0/0.75 blend=0.25
 -> Ground [IsGround=true] exit=0/0.75 blend=0.1
 -> Fall [] exit=1/0.75 blend=0.09706658
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnJumpEnter 
STATE Attack1HandCRight motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3} mirror 0
 -> Exit [] exit=1/0.82558143 blend=0.25
STATE Defense motion {fileID: 1660466477617088996, path: Assets/Art/Models/YBot/HomeMade/shieldUp 1.fbx, type: 3} mirror 0
 -> Idle [Defense=false] exit=0/0.16666669 blend=0.25
STATE Fall motion {fileID: 7400000, path: Assets/Art/Models/YBot/Extra/ybot@Falling Idle.fbx, type: 3} mirror 0
 -> Roll [Roll=true] exit=0/0.6428572 blend=0.25
 -> Ground [IsGround=true] exit=0/0.6428572 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnFallEnter 
STATE Attack1HandBRight motion {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3} mirror 0
 -> Attack1HandCRight [Attack=true & L1R0=false] exit=1/0.6864644 blend=0.26837432
 -> Exit [] exit=1/0.8369565 blend=0.25
STATE Ground motion {fileID: 7877826919108529379} mirror 0
 -> Fall [IsGround=false] exit=0/0.8228347 blend=0.25
 -> BackJump [Roll=true & Forward<0.1] exit=0/0.8228347 blend=0.25
 -> Roll [Roll=true] exit=0/0.82427466 blend=0
 -> Jump [Jump=true] exit=0/0.8228347 blend=0.25
 -> Attack [Attack=true] exit=0/0.754902 blend=0.25
 -> CounterBack [CounterBack=true] exit=0/0.74402726 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnGroundEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMClearSignals   ClearAtEnter:   - Jump   - Roll   - Attack   - OnHit   - Stunned   - CounterBack   ClearAtExit: [] 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnExit   OnExitMessages:   - OnGroundExit 
STATE CounterBack motion {fileID: 5936081455157605705, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3} mirror 0
 -> LocalMotion [] exit=1/0.7876459 blend=0.24999994
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnCounterBackEnter 
STATE OnHit motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield impact (3).fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.6428573 blend=0.12820512
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnHitEnter 
MACHINE Defense
STATE Attack1HandALeft motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3} mirror 1
 -> Attack1HandBLeft [Attack=true & L1R0=true] exit=1/0.5534474 blend=0.16560382
 -> Exit [] exit=1/0.8333334 blend=0.25
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnAttack1HandAEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnUpdate   OnUpdateMessages:   - OnAttack1HandAUpdate 
MACHINE Stunned
STATE BackJump motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield jump (2).fbx, type: 3} mirror 0
 -> Ground [] exit=1/0.7413793 blend=0.25
 callback   m_Enabled: 0   m_EditorHideFlags: 0   class: Assembly-CSharp::FSMOnEnter   OnEnterMessages:   - OnJBackJumpEnter 
 callback   m_Enabled: 1   m_EditorHideFlags: 0   class: '::'   OnUpdateMessages:   - OnJBackJumpUpdate 
STATE Attack1HandCLeft motion {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3} mirror 1
 -> Exit [] exit=1/0.82558143 blend=0.25
```

## 子状态机 Attack

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Attack
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: -5620461776085333971}
    m_Position: {x: 350, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 692553518023809241}
    m_Position: {x: 600, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -578182844925211392}
    m_Position: {x: 850, y: 20, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 8723988983122270374}
    m_Position: {x: 850, y: 260, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -7443582061837146973}
    m_Position: {x: 600, y: 260, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 5851503901902501716}
    m_Position: {x: 350, y: 260, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions:
  - {fileID: -2450436794568011541}
  - {fileID: 8640237956224503991}
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours:
  - {fileID: 2859355339847727341}
  m_AnyStatePosition: {x: 90, y: 30, z: 0}
  m_EntryPosition: {x: 370, y: 140, z: 0}
  m_ExitPosition: {x: 620, y: 130, z: 0}
  m_ParentStateMachinePosition: {x: 520, y: -100, z: 0}
  m_DefaultState: {fileID: -5620461776085333971}
```

## 子状态机 Base Layer

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Base Layer
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 4798325639072264496}
    m_Position: {x: -180, y: 300, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -1075412776059859253}
    m_Position: {x: -410, y: 190, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -3668219171917350042}
    m_Position: {x: 70, y: 200, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 4669191615468142164}
    m_Position: {x: -180, y: 400, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -4509539881530092595}
    m_Position: {x: -410, y: 400, z: 0}
  m_ChildStateMachines:
  - serializedVersion: 1
    m_StateMachine: {fileID: -6377316153157889032}
    m_Position: {x: 70, y: 400, z: 0}
  - serializedVersion: 1
    m_StateMachine: {fileID: -731704319760448605}
    m_Position: {x: 70, y: 300, z: 0}
  - serializedVersion: 1
    m_StateMachine: {fileID: 5982534267932317987}
    m_Position: {x: -180, y: 120, z: 0}
  m_AnyStateTransitions:
  - {fileID: -2051897607419389864}
  - {fileID: -1041096659068763771}
  - {fileID: -6983425534959314808}
  - {fileID: -4882536311788601575}
  - {fileID: 1564790765589946606}
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: -160, y: 200, z: 0}
  m_EntryPosition: {x: 330, y: 310, z: 0}
  m_ExitPosition: {x: 320, y: 210, z: 0}
  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}
  m_DefaultState: {fileID: 768722529208331064}
```

## 子状态机 LocalMotion

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: LocalMotion
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 768722529208331064}
    m_Position: {x: 300, y: 100, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -705272026773296075}
    m_Position: {x: 300, y: 0, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 642343475756091739}
    m_Position: {x: 600, y: 0, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -5609011207895696859}
    m_Position: {x: 600, y: 100, z: 0}
  - serializedVersion: 1
    m_State: {fileID: 6798184785111370699}
    m_Position: {x: 300, y: 210, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 300, y: -100, z: 0}
  m_EntryPosition: {x: 100, y: 0, z: 0}
  m_ExitPosition: {x: 500, y: -100, z: 0}
  m_ParentStateMachinePosition: {x: 30, y: 100, z: 0}
  m_DefaultState: {fileID: 768722529208331064}
```

## 子状态机 Defense

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Defense
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: 162458487028366779}
    m_Position: {x: 260, y: 10, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -2378473349639837137}
    m_Position: {x: 260, y: 120, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 50, y: 20, z: 0}
  m_EntryPosition: {x: 50, y: 120, z: 0}
  m_ExitPosition: {x: 500, y: -40, z: 0}
  m_ParentStateMachinePosition: {x: 800, y: 20, z: 0}
  m_DefaultState: {fileID: -2378473349639837137}
```

## 子状态机 Stunned

```yaml
AnimatorStateMachine:
  serializedVersion: 7
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Stunned
  m_ChildStates:
  - serializedVersion: 1
    m_State: {fileID: -9221816302317227615}
    m_Position: {x: 270, y: 90, z: 0}
  - serializedVersion: 1
    m_State: {fileID: -4632551590239015428}
    m_Position: {x: 530, y: 90, z: 0}
  m_ChildStateMachines: []
  m_AnyStateTransitions: []
  m_EntryTransitions: []
  m_StateMachineTransitions: {}
  m_StateMachineBehaviours: []
  m_AnyStatePosition: {x: 60, y: 30, z: 0}
  m_EntryPosition: {x: 60, y: 90, z: 0}
  m_ExitPosition: {x: 550, y: 0, z: 0}
  m_ParentStateMachinePosition: {x: 270, y: 20, z: 0}
  m_DefaultState: {fileID: -9221816302317227615}
```

## 参数与层

```yaml
  m_AnimatorParameters:
  - m_Name: Forward
    m_Type: 1
    m_DefaultFloat: 1
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Right
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: BackJumpVelocity
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: AttackVelocity
    m_Type: 1
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Jump
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Roll
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Attack
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: OnHit
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Die
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Block
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Stunned
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: CounterBack
    m_Type: 9
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: IsGround
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 1
    m_Controller: {fileID: 9100000}
  - m_Name: L1R0
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: Defense
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 1
    m_Controller: {fileID: 9100000}
  - m_Name: Lock
    m_Type: 4
    m_DefaultFloat: 0
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  - m_Name: RollSpeed
    m_Type: 1
    m_DefaultFloat: 1
    m_DefaultInt: 0
    m_DefaultBool: 0
    m_Controller: {fileID: 9100000}
  m_AnimatorLayers:
  - serializedVersion: 5
    m_Name: Base Layer
    m_StateMachine: {fileID: -1599803031142037396}
    m_Mask: {fileID: 0}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 0
    m_IKPass: 1
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {fileID: 9100000}
  - serializedVersion: 5
    m_Name: Defense
    m_StateMachine: {fileID: 4957894065094788312}
    m_Mask: {fileID: 31900000, guid: 313cf7c88aebfbe41be7518fe555aab3, type: 2}
    m_Motions: []
    m_Behaviours: []
    m_BlendingMode: 0
    m_SyncedLayerIndex: -1
    m_DefaultWeight: 1
    m_IKPass: 0
    m_SyncedLayerAffectsTiming: 0
    m_Controller: {fileID: 9100000}
  m_EvaluateTransitionsOnStart: 1
```

## Assets/Art/Animator/Actor1Hand.overrideController

```yaml
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!221 &22100000
AnimatorOverrideController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Actor1Hand
  m_Controller: {fileID: 9100000, path: Assets/Art/Animator/Actor.controller, type: 2}
  m_Clips: []
```

## Assets/Art/Animator/Actor2Hands.overrideController

```yaml
%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!221 &22100000
AnimatorOverrideController:
  m_ObjectHideFlags: 0
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Actor2Hands
  m_Controller: {fileID: 9100000, path: Assets/Art/Animator/Actor.controller, type: 2}
  m_Clips:
  - m_OriginalClip: {fileID: 8943612588035411156, path: Assets/Art/Models/Backups/darksouls_base2_backup.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0000out.fbx, type: 3}
  - m_OriginalClip: {fileID: 1660466477617088996, path: Assets/Art/Models/YBot/HomeMade/shieldUp 1.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0001out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield walk.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0200out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield walk (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0201out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield strafe.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0203out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield run (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0501out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield run.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0500out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield strafe (4).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a10_0503out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4000out.fbx, type: 3}
  - m_OriginalClip: {fileID: -203655887218126122, path: Assets/Art/Models/YBot/Extra/ybot@Stable Sword Inward Slash.fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4001out.fbx, type: 3}
  - m_OriginalClip: {fileID: 7400000, path: Assets/Art/Models/YBot/SwordAndShield/sword and shield slash (2).fbx, type: 3}
    m_OverrideClip: {fileID: 7400000, path: Assets/Art/Animations/2hands/a20_4002out.fbx, type: 3}
```

## Blend Tree与入口/收尾行为补充

下列保留源配置，便于核查方向坐标、入口选择和子状态机挂接的收尾回调。

```yaml
# fileID: -2450436794568011541
AnimatorTransition:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: 
  m_Conditions:
  - m_ConditionMode: 2
    m_ConditionEvent: L1R0
    m_EventTreshold: 0
  m_DstStateMachine: {fileID: 0}
  m_DstState: {fileID: -5620461776085333971}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  serializedVersion: 1
```

```yaml
# fileID: -2430938923378319942
BlendTree:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: BlendTree
  m_Childs: []
  m_BlendParameter: Forward
  m_BlendParameterY: Blend
  m_MinThreshold: 0
  m_MaxThreshold: 1
  m_UseAutomaticThresholds: 1
  m_NormalizedBlendValues: 0
  m_BlendType: 0
```

```yaml
# fileID: 2859355339847727341
MonoBehaviour:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_GameObject: {fileID: 0}
  m_Enabled: 1
  m_EditorHideFlags: 0
  m_Script: {fileID: 11500000, guid: 8411e73e86cb988498efcd5f819355c0, type: 3}
  m_Name: 
  m_EditorClassIdentifier: Assembly-CSharp::FSMOnExit
  OnExitMessages:
  - OnAttackExit
```

```yaml
# fileID: 7877826919108529379
BlendTree:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: Ground
  m_Childs:
  - serializedVersion: 2
    m_Motion: {fileID: 8943612588035411156, guid: b96c15486a70bbc4d9c35cffa9506aa2, type: 3}
    m_Threshold: 0
    m_Position: {x: 0, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 06ecddf80773d7047b67421c49f71b44, type: 3}
    m_Threshold: 1
    m_Position: {x: 0, y: 1}
    m_TimeScale: 1.2
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ff39722c6e51da1449fe51444d6d38ff, type: 3}
    m_Threshold: 2
    m_Position: {x: 0, y: 2}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: f20256b87f75e404da97ffb66d093a21, type: 3}
    m_Threshold: 3
    m_Position: {x: 0, y: -1}
    m_TimeScale: 1.2
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ca128265afc9a4e4bb61b76cbf43939a, type: 3}
    m_Threshold: 4
    m_Position: {x: 0, y: -2}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 64e114b258e0f374b9a9bee15fecfa49, type: 3}
    m_Threshold: 5
    m_Position: {x: 1, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 1a691e0ad9c30f249905effc398e6372, type: 3}
    m_Threshold: 6
    m_Position: {x: 2, y: 0}
    m_TimeScale: 1
    m_CycleOffset: 0
    m_DirectBlendParameter: Forward
    m_Mirror: 0
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 64e114b258e0f374b9a9bee15fecfa49, type: 3}
    m_Threshold: 7
    m_Position: {x: -1, y: 0}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: 1a691e0ad9c30f249905effc398e6372, type: 3}
    m_Threshold: 8
    m_Position: {x: -2, y: 0}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  - serializedVersion: 2
    m_Motion: {fileID: 7400000, guid: ca128265afc9a4e4bb61b76cbf43939a, type: 3}
    m_Threshold: 9
    m_Position: {x: -2.01, y: -2.03}
    m_TimeScale: 0.8
    m_CycleOffset: 0.5
    m_DirectBlendParameter: Forward
    m_Mirror: 1
  m_BlendParameter: Forward
  m_BlendParameterY: Right
  m_MinThreshold: 0
  m_MaxThreshold: 9
  m_UseAutomaticThresholds: 0
  m_NormalizedBlendValues: 0
  m_BlendType: 2
```

```yaml
# fileID: 8640237956224503991
AnimatorTransition:
  m_ObjectHideFlags: 1
  m_CorrespondingSourceObject: {fileID: 0}
  m_PrefabInstance: {fileID: 0}
  m_PrefabAsset: {fileID: 0}
  m_Name: 
  m_Conditions:
  - m_ConditionMode: 1
    m_ConditionEvent: L1R0
    m_EventTreshold: 0
  m_DstStateMachine: {fileID: 0}
  m_DstState: {fileID: 5851503901902501716}
  m_Solo: 0
  m_Mute: 0
  m_IsExit: 0
  serializedVersion: 1
```
