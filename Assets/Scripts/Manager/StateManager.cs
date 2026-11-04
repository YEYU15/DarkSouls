using UnityEngine;
using UnityEngine.UIElements.Experimental;

public class StateManager : ActorManagerInterface
{
    /// <summary>最大生命值</summary>
    [Header("Health / 生命值设定")]
    public float MaxHP = 15.0f; 
    /// <summary>当前生命值</summary>
    public float HP = 15.0f;    
    /// <summary>角色状态管理器保存的基础攻击力数值，不是武器模型上的WeaponData.ATK。</summary>
    public float ATK = 10.0f;

    /// <summary>角色当前是否处于Ground动画状态，由Update同步。</summary>
    [Header("Basic States / 基础人物状态")]
    public bool IsGround;
    /// <summary>角色当前是否处于Jump动画状态，由Update同步。</summary>
    public bool IsJump;
    /// <summary>预留的下落状态字段；当前Update没有同步它，不作为背包打开守卫。</summary>
    public bool IsFall;
    /// <summary>角色当前是否处于Roll动画状态，由Update同步。</summary>
    public bool IsRoll;
    /// <summary>角色当前是否处于BackJump动画状态，由Update同步。</summary>
    public bool IsBackJump;
    /// <summary>角色当前动画是否带左手或右手攻击标签，由Update同步。</summary>
    public bool IsAttack;
    /// <summary>角色当前是否处于OnHit受击动画状态，由Update同步。</summary>
    public bool IsOnHit;
    /// <summary>角色当前是否处于Die死亡动画状态，由Update同步。</summary>
    public bool IsDie;
    /// <summary>角色当前是否允许防御且正在播放防御层的Defense动画。</summary>
    public bool IsDefense;
    // --- 弹反（盾反）相关基础状态 ---
    /// <summary>是否正在播放弹反动画（包含前摇、判定、后摇）</summary>
    public bool IsCounterBack;
    /// <summary>弹反判定窗口是否开启</summary>
    public bool IsCounterBackEnable;

    /// <summary>举盾防御时受到攻击的特殊状态（防住攻击后的硬直/后退）。</summary>
    public bool IsBlock;

    /// <summary>当前是否允许角色进行防御操作</summary>
    [Header("Composite States / 复合状态")]
    public bool IsAllowDefense;
    /// <summary>无敌帧</summary>
    public bool IsInvincible;

    /// <summary>处于有效弹反判定帧内（此时如果受击，则判定为完美弹反敌人）</summary>
    public bool IsCounterBackSuccess;
    /// <summary>处于弹反动作中，但不在有效判定帧内</summary>
    public bool IsCounterBackFailure;

    void Start()
    {
        HP = MaxHP;
    }

    void Update()
    {
        // --- 每帧从动画控制器 (ActorController) 同步角色状态 ---

        IsGround = actorManager.actorController.CheckState("Ground");
        IsJump = actorManager.actorController.CheckState("Jump");
        IsRoll = actorManager.actorController.CheckState("Roll");
        IsBackJump = actorManager.actorController.CheckState("BackJump");

        // 只要播放了左手或右手攻击标签的动画，即视为正在攻击
        IsAttack = actorManager.actorController.CheckStateTag("AttackTagR") || actorManager.actorController.CheckStateTag("AttackTagL");

        IsOnHit = actorManager.actorController.CheckState("OnHit");
        IsDie = actorManager.actorController.CheckState("Die");
        IsBlock = actorManager.actorController.CheckState("Block");

        // 是否处于弹反动画中
        IsCounterBack = actorManager.actorController.CheckState("CounterBack");
        // 只有在弹反判定窗口开启时，才算完美弹反区间
        IsCounterBackSuccess = IsCounterBackEnable;
        // 在弹反动作中，但判定窗口未开启（前摇或后摇大破绽），此时挨打属于弹反失败
        IsCounterBackFailure = IsCounterBack && !IsCounterBackEnable;

        // 允许防御的条件：角色在地面上（Ground），或者刚经历了举盾受击（Block）且还未解除防御
        IsAllowDefense = IsGround || IsBlock;
        // 实际防御状态：必须在允许防御的前提下，且动画状态机当前处于防御动画的层级中
        IsDefense = IsAllowDefense && actorManager.actorController.CheckState("Defense", "Defense");
        // 翻滚、后跳和Timeline播放（开箱、拉杆、处决）期间无敌；
        // Timeline播放期间敌人无法打断这些动作，保证开箱/拉杆/处决能自然播完
        IsInvincible = actorManager.actorController.IsExecuting || IsRoll || IsBackJump || actorManager.directorManager.IsPlaying();
    }

    public void ChangeHP(float value)
    {
        HP += value;
        HP = Mathf.Clamp(HP, 0, MaxHP);
    }

    public void SetIsCounterBack(bool value)
    {
        IsCounterBackEnable = value;
    }
}
