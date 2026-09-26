using UnityEngine;
using UnityEngine.UIElements.Experimental;

public class StateManager : ActorManagerInterface
{
    [Header("Health / 生命值设定")]
    public float MaxHP = 15.0f; // 最大生命值
    public float HP = 15.0f;    // 当前生命值
    public float ATK = 10.0f;

    [Header("Basic States / 基础人物状态")]
    public bool IsGround;
    public bool IsJump;
    public bool IsFall;
    public bool IsRoll;
    public bool IsBackJump;
    public bool IsAttack;
    public bool IsOnHit;
    public bool IsDie;
    public bool IsDefense;
    // --- 弹反（盾反）相关基础状态 ---
    // 是否正在播放弹反动画（包含前摇、判定、后摇）
    public bool IsCounterBack;
    // 弹反判定窗口是否开启
    public bool IsCounterBackEnable;

    /// 举盾防御时受到攻击的特殊状态（防住攻击后的硬直/后退）
    public bool IsBlock;

    [Header("Composite States / 复合状态")]
    // 当前是否允许角色进行防御操作
    public bool IsAllowDefense;
    // 无敌帧 
    public bool IsInvincible;

    // 处于有效弹反判定帧内（此时如果受击，则判定为完美弹反敌人）
    public bool IsCounterBackSuccess;
    // 处于弹反动作中，但不在有效判定帧内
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
        // 翻滚和后跳动画的无敌帧
        IsInvincible = IsRoll || IsBackJump;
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
