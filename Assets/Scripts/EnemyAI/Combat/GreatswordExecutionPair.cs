using UnityEngine;

/// <summary>在验收场景对齐并播放素材包的双人处决。</summary>
public sealed class GreatswordExecutionPair : MonoBehaviour
{
    /// <summary>处决发起者。</summary>
    private GreatswordEnemyController attacker;

    /// <summary>处决受击者。</summary>
    private GreatswordEnemyController victim;

    /// <summary>素材包处决变体的 Animator 状态名。</summary>
    private const string StatePath = "Base Layer.Executions.";
    private string state;
    private string TargetStatePath => StatePath + "Execution_Target_" + state.Substring(state.Length - 2);

    /// <summary>是否已经结算本次处决的伤害。</summary>
    private bool applied;

    /// <summary>受击者在短时间内开始倒地的剪辑帧。</summary>
    private float impactTime;

    /// <summary>检查目标条件和对齐路径，随后锁定双方并同时播放。</summary>
    public bool TryStart(GreatswordEnemyController source, GreatswordEnemyController target, string moveId)
    {
        if (attacker != null || !source.IsReadyForMove || !target.IsReadyForMove ||
            target.Actor.stateManager.HP > source.Actor.weaponManager.weaponControllerRight.GetAtk() ||
            !source.Actor.battleManager.HasClearAttackPath(target.transform)) return false;

        Vector3 offset = target.transform.position - source.transform.position;
        offset.y = 0f;
        if (offset.sqrMagnitude < 0.16f || offset.sqrMagnitude > 4.84f) return false;
        var forward = offset.normalized;
        float spacing = moveId == "Execution_01" ? 1.9f : moveId == "Execution_02" ? 2.15f : 1.15f;
        var origin = target.transform.position - forward * spacing;
        if (Physics.Linecast(source.transform.position + Vector3.up, origin + Vector3.up,
            LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore)) return false;

        attacker = source;
        victim = target;
        state = moveId;
        impactTime = (moveId == "Execution_01" ? 74f : moveId == "Execution_02" ? 46f : 57f) / 60f;
        applied = false;
        attacker.BeginExecution(origin, Quaternion.LookRotation(forward), true);
        victim.BeginExecution(target.transform.position, Quaternion.LookRotation(-forward), true, isVictim: true);
        attacker.SetAttackPlayback(attacker.AttackPlaybackSpeed);
        victim.SetAttackPlayback(attacker.AttackPlaybackSpeed);
        attacker.animator.Play(StatePath + state, 0, 0f);
        victim.animator.Play(TargetStatePath, 0, 0f);
        return true;
    }

    /// <summary>同步处决伤害和结束时机，暂停时动画时间停止。</summary>
    private void Update()
    {
        if (attacker == null) return;
        var motion = attacker.animator.GetCurrentAnimatorStateInfo(0);
        if (!motion.IsName(StatePath + state)) return;
        if (!applied && attacker.AttackAnimationSeconds(motion) >= impactTime) ApplyDamage();
        if (motion.normalizedTime >= 1f) Finish();
    }

    /// <summary>调用正式伤害入口，并延迟死亡动画到配对动作结束。</summary>
    private void ApplyDamage()
    {
        applied = true;
        var weapon = attacker.Actor.weaponManager.weaponControllerRight;
        victim.Actor.HitOrDie(weapon, false, victim.transform.position + Vector3.up,
            attacker.PlayerModel.transform.forward, 1f, true);
    }

    /// <summary>解除双方锁定，致死目标停留在本次受害者片段的末帧。</summary>
    private void Finish()
    {
        if (!applied) ApplyDamage();
        attacker.RestoreAttackPlayback();
        victim.RestoreAttackPlayback();
        attacker.EndExecution();
        victim.EndExecution();
        if (victim.Actor.stateManager.HP <= 0f)
        {
            victim.Actor.Die();
            victim.animator.ResetTrigger("Die");
            victim.animator.Play(TargetStatePath, 0, 0.999f);
        }
        attacker = null;
        victim = null;
    }

    /// <summary>关闭处决组件时释放处决锁。</summary>
    private void OnDisable()
    {
        if (attacker == null) return;
        attacker.RestoreAttackPlayback();
        attacker.EndExecution();
        if (victim != null)
        {
            victim.RestoreAttackPlayback();
            victim.EndExecution();
        }
        attacker = null;
        victim = null;
    }
}
