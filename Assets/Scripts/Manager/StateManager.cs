using UnityEngine;
using UnityEngine.UIElements.Experimental;

/// <summary>保存生命值以及伤害、格挡和弹反使用的当前动画状态；动作入口的过渡判断由ActorController负责。</summary>
public class StateManager : ActorManagerInterface
{
    /// <summary>开启无敌的闪避状态，零表示关闭。</summary>
    private int invincibleDodgeState;

    /// <summary>最大生命值</summary>
    [Header("Health / 生命值设定")]
    public float MaxHP = 15.0f; 
    /// <summary>当前生命值</summary>
    public float HP = 15.0f;    
    /// <summary>角色状态管理器保存的基础攻击力数值，不是武器模型上的WeaponData.ATK。</summary>
    public float ATK = 10.0f;

    /// <summary>最大耐力值，决定左上角耐力条的上限。</summary>
    [Header("Stamina / 耐力值设定")]
    public float MaxStamina = 100.0f;
    /// <summary>当前耐力值，供玩家奔跑、闪避、攻击与格挡消耗。</summary>
    public float Stamina = 100.0f;
    /// <summary>未举盾时每秒恢复的基础耐力值。</summary>
    [Min(1f)]
    public float StaminaRegenRate = 45.0f;
    /// <summary>举盾防御期间的耐力恢复倍率，按魂系手感大幅降低恢复速度。</summary>
    [Range(0.05f, 1f)]
    public float GuardStaminaRegenMultiplier = 0.2f;
    /// <summary>每次消耗耐力后需要停顿的秒数，停顿结束后才开始自然恢复。</summary>
    [Min(0f)]
    public float StaminaRegenDelay = 0.7f;
    /// <summary>允许开始自然恢复耐力的最早游戏时间。</summary>
    private float _staminaRegenBlockedUntil;
    /// <summary>耐力被耗空后暂时禁止重新起跑，待耐力恢复到上限的20%后再解除。</summary>
    private bool _sprintExhausted;

    /// <summary>当前是否仍有可用耐力，允许发起消耗耐力的动作。</summary>
    public bool HasStamina => Stamina > 0f;
    /// <summary>当前是否允许继续或重新开始奔跑。</summary>
    public bool CanSprint => !_sprintExhausted && Stamina > 0f;

    /// <summary>角色当前是否处于Ground动画状态，由Update同步。</summary>
    [Header("Basic States / 基础人物状态")]
    public bool IsGround;
    /// <summary>角色当前是否处于Roll动画状态，由Update同步。</summary>
    public bool IsRoll;
    /// <summary>角色当前是否处于BackJump动画状态，由Update同步。</summary>
    public bool IsBackJump;
    /// <summary>角色当前是否处于普通死亡或处决倒地死亡状态，由Update同步。</summary>
    public bool IsDie;
    /// <summary>角色当前是否允许防御，在Inspector中显示。</summary>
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

    /// <summary>角色启动时将生命值与耐力值初始化为各自上限。</summary>
    void Start()
    {
        HP = MaxHP;
        Stamina = MaxStamina;
    }

    /// <summary>Unity每帧同步动画状态，并在Inspector显示当前无敌判定。</summary>
    void Update()
    {
        // --- 每帧从动画控制器 (ActorController) 同步角色状态 ---

        IsGround = actorManager.actorController.CheckState("Ground");
        IsRoll = actorManager.actorController.CheckState("Roll");
        IsBackJump = actorManager.actorController.CheckState("BackJump");

        IsDie = actorManager.actorController.CheckState("Die") ||
            actorManager.actorController.CheckState("BackstabDeath") ||
            actorManager.actorController.CheckState("RiposteDeath");
        IsBlock = actorManager.actorController.CheckState("Block") || IsShieldBlocking();

        // 是否处于弹反动画中
        IsCounterBack = actorManager.actorController.CheckState("CounterBack");
        // 只有在弹反判定窗口开启时，才算完美弹反区间
        IsCounterBackSuccess = IsCounterBackEnable;
        // 在弹反动作中，但判定窗口未开启（前摇或后摇大破绽），此时挨打属于弹反失败
        IsCounterBackFailure = IsCounterBack && !IsCounterBackEnable;

        // 允许防御的条件：角色在地面上（Ground），或者刚经历了举盾受击（Block）且还未解除防御
        IsAllowDefense = IsGround || IsBlock;
        // 实际防御状态：必须在允许防御的前提下，且动画状态机当前处于防御动画的层级中
        IsDefense = actorManager.weaponManager.IsTwoHandShield ? HasActiveDefense() :
            IsAllowDefense && actorManager.actorController.animator.GetBool("Defense") &&
            actorManager.actorController.animator.GetLayerWeight(actorManager.actorController.animator.GetLayerIndex("Defense")) > 0f &&
            HasRaisedOneHandShield();
        IsInvincible = HasInvincibility();
    }

    /// <summary>持盾或抬盾约十分之一秒后允许格挡，沿用原举盾混合的响应时间；松键由上方输入判断立即解除。</summary>
    private bool HasRaisedOneHandShield()
    {
        Animator animator = actorManager.actorController.animator;
        int layer = animator.GetLayerIndex("Defense");
        // 放盾途中重新按下时，先等新的抬盾动作接手，避免沿用上一次抬盾的进度。
        if (animator.IsInTransition(layer) && animator.GetNextAnimatorStateInfo(layer).IsName("OneHandGuardLower"))
            return false;
        AnimatorStateInfo pose = animator.GetCurrentAnimatorStateInfo(layer);
        return pose.IsName("Defense") || (pose.IsName("OneHandGuardRaise") && pose.normalizedTime * pose.length >= 0.1f);
    }

    /// <summary>检查共持盾的全身挡击，包括开始和结束时的动画混合。</summary>
    internal bool IsShieldBlocking()
    {
        if (!actorManager.weaponManager.IsTwoHandShield) return false;
        Animator animator = actorManager.actorController.animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        if (!animator.IsInTransition(0)) return current.IsName("ShieldBlock");

        AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
        return next.IsName("ShieldBlock") || (current.IsName("ShieldBlock") && next.IsName("Ground"));
    }

    /// <summary>共持盾在命中时读当前举盾状态。盾举到位且仍按住防御键时可以格挡。</summary>
    internal bool HasActiveDefense()
    {
        if (!actorManager.weaponManager.IsTwoHandShield) return IsDefense;

        ActorController actor = actorManager.actorController;
        Animator animator = actor.animator;
        if (HP <= 0 || actor.IsDead || actor.IsExecuting || animator.GetBool("Lock") ||
            !animator.GetBool("IsGround") || !animator.GetBool("ShieldGuardHeld")) return false;

        if (!IsShieldBlocking() && (!actor.PI.inputEnabled || animator.IsInTransition(0) || !actor.CheckState("Ground")))
            return false;

        int layer = animator.GetLayerIndex("Shield Guard");
        return !animator.IsInTransition(layer) && animator.GetCurrentAnimatorStateInfo(layer).IsName("ShieldGuardHold");
    }

    // 大剑兵还会按当前侧闪动作检查无敌时间。
    /// <summary>命中时读取闪避事件留下的开关。过渡到其他动作时，旧闪避的开关立即失效。</summary>
    internal bool HasInvincibility()
    {
        ActorController actor = actorManager.actorController;
        if (actor.IsExecuting || actorManager.directorManager.BlocksActorActions()) return true;
        if (actor is GreatswordEnemyController sword && sword.HasDashInvincibility) return true;

        Animator animator = actor.animator;
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        if (!(actor is PlayerController)) return current.IsName("Roll") || current.IsName("BackJump");

        AnimatorStateInfo dodge = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : current;
        return invincibleDodgeState != 0 && dodge.fullPathHash == invincibleDodgeState;
    }

    /// <summary>由翻滚或后跳剪辑开启和关闭无敌。同一状态的关闭事件清除对应开关。</summary>
    internal void SetDodgeInvincibility(AnimationEvent animationEvent, bool enabled)
    {
        AnimatorStateInfo source = animationEvent.animatorStateInfo;
        if (!source.IsName("Roll") && !source.IsName("BackJump")) return;

        if (enabled)
        {
            invincibleDodgeState = source.fullPathHash;
        }
        else if (invincibleDodgeState == source.fullPathHash)
        {
            ClearDodgeInvincibility();
        }
    }

    internal void ClearDodgeInvincibility()
    {
        invincibleDodgeState = 0;
    }

    /// <summary>增减角色当前生命值，并将结果限制在0到最大生命值之间。</summary>
    public void ChangeHP(float value)
    {
        HP += value;
        HP = Mathf.Clamp(HP, 0, MaxHP);
    }

    /// <summary>尝试消耗一次动作耐力；只要当前耐力大于0即允许出招并扣至最低0，同时刷新恢复停顿时间。</summary>
    public bool TryConsumeStamina(float amount)
    {
        if (amount <= 0f) return true;
        if (Stamina <= 0f) return false;
        ConsumeStaminaForced(amount);
        return true;
    }

    /// <summary>强制扣除指定耐力（例如举盾格挡受击），扣至0时标记奔跑耗尽并刷新恢复停顿时间。</summary>
    public void ConsumeStaminaForced(float amount)
    {
        if (amount <= 0f) return;
        Stamina = Mathf.Max(0f, Stamina - amount);
        _staminaRegenBlockedUntil = Time.time + StaminaRegenDelay;
        if (Stamina <= 0f) _sprintExhausted = true;
    }

    /// <summary>按时间持续扣除耐力（用于奔跑），耐力归零时锁定重新起跑直到恢复至安全阈值。</summary>
    public void ConsumeContinuousStamina(float ratePerSecond, float deltaTime)
    {
        if (ratePerSecond <= 0f || deltaTime <= 0f) return;
        Stamina = Mathf.Max(0f, Stamina - ratePerSecond * deltaTime);
        _staminaRegenBlockedUntil = Time.time + StaminaRegenDelay;
        if (Stamina <= 0f) _sprintExhausted = true;
    }

    /// <summary>在停顿时间结束后平滑恢复耐力，举盾期间按较低倍率恢复；回升到上限20%后解除奔跑耗尽锁定。</summary>
    public void RecoverStamina(float deltaTime, bool isGuarding)
    {
        if (deltaTime <= 0f || HP <= 0f || IsDie || Time.time < _staminaRegenBlockedUntil) return;
        if (Stamina >= MaxStamina)
        {
            Stamina = MaxStamina;
            _sprintExhausted = false;
            return;
        }
        float rate = StaminaRegenRate * (isGuarding ? GuardStaminaRegenMultiplier : 1f);
        Stamina = Mathf.Min(MaxStamina, Stamina + rate * deltaTime);
        if (_sprintExhausted && Stamina >= MaxStamina * 0.2f) _sprintExhausted = false;
    }

    /// <summary>立即回满耐力并解除恢复延迟和奔跑耗尽状态，供检查点休息或复活时调用。</summary>
    public void RestoreFullStamina()
    {
        Stamina = MaxStamina;
        _staminaRegenBlockedUntil = 0f;
        _sprintExhausted = false;
    }

    /// <summary>开关弹反有效判定窗口，由动画事件调用。</summary>
    public void SetIsCounterBack(bool value)
    {
        IsCounterBackEnable = value;
    }
}
