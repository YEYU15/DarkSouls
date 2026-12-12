#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>手动面板的地面与空中收剑验收，使用临时动画覆盖器，仅在最终收势衔接地面待机。</summary>
public sealed class GreatswordRecoveryPreview : GreatswordGripPose, IDisposable
{
    /// <summary>验收版本标识，显示在面板与加载记录中，用于确认 Unity 已加载这轮代码。</summary>
    public const string Revision = "2026-11-17 R12";
    /// <summary>试验动画目录，不覆盖原始动作。</summary>
    public const string Folder = "Assets/Art/Animator/Enemies/Greatsword/RecoveryPreview";
    /// <summary>前置片段保留原身体动作并补写战斗握姿；其中已报告刀路异常的招式另按原素材校正武器方向。</summary>
    public static readonly string[] AttackGripSources =
    {
        "Combo_Attack_01_01", "Tornado_Attack_Start", "Tornado_Attack_Loop",
        "Jump_Combat_Start_0", "Jump_Combat_Loop_0", "Attack_Up_Floor_To_Air",
        "Combo_Attack_Air_All", "Tornado_Attack_Air_Start", "Tornado_Attack_Air_Loop", "Tornado_Attack_Air_End",
        "Attack_Up_Air_To_Air", "Dash_Air_Attack",
        "Attack_Air_to_Floor_01_Start", "Attack_Air_to_Floor_01_Loop",
        "Attack_Air_to_Floor_02_Start", "Attack_Air_to_Floor_02_Loop",
        "Attack_Air_to_Floor_03_Start", "Attack_Air_to_Floor_03_Loop"
    };
    /// <summary>验收场景中的玩家目标，按原动作入口传入，供各刀前摇的追踪事件读取。</summary>
    private readonly ActorManager trackingTarget;
    /// <summary>试验前的控制器，退出时恢复。</summary>
    private RuntimeAnimatorController original;
    /// <summary>进入试验前握剑组件是否启用。</summary>
    private bool carryEnabled;
    /// <summary>试验前的可见剑位置，退出时恢复。</summary>
    private Vector3 previousPosition;
    /// <summary>试验前的可见剑旋转，退出时恢复。</summary>
    private Quaternion previousRotation;
    /// <summary>开始覆盖前攻击盒节点的局部位置，退出后与握剑角度一同恢复。</summary>
    private Vector3 previousBladePosition;
    /// <summary>用户是否打开了独立验收面板。普通按钮借用同一覆盖器时不打开验收面板。</summary>
    public bool IsOpen { get; private set; }

    /// <summary>绑定当前大剑兵，直到点击试玩才创建覆盖器。</summary>
    public GreatswordRecoveryPreview(GreatswordEnemyController controller, ActorManager target) : base(controller)
    {
        trackingTarget = target;
    }

    /// <summary>显示地面攻击及一键空中动作按钮；空中连段结束后沿原流程落地收剑。</summary>
    public bool Draw(ref string message)
    {
        if (!IsOpen)
        {
            if (GUILayout.Button("攻击收剑验收（地面 / 空中）")) message = Play();
            return IsOpen;
        }
        GUILayout.Label("攻击收剑验收 · " + Revision);
        GUILayout.Label("正面站位（米）");
        GUILayout.BeginHorizontal();
        foreach (float distance in new[] { .82f, 1.10f, 2.20f, 2.60f })
            if (GUILayout.Button(distance.ToString("F2")))
                Object.FindAnyObjectByType<EnemyCombatB4Panel>().Place(new Vector3(0f, 0f, distance));
        GUILayout.EndHorizontal();
        if (GUILayout.Button("单刀（已验收）")) message = Play();
        foreach (var move in GroundSingles)
            if (GUILayout.Button(move.Label + " · 收剑试验")) message = Play(move.Id);
        GUILayout.Label("地面连招 · 完整播放");
        foreach (var move in GroundCombos)
            if (GUILayout.Button(move.Label + " · 末段收剑")) message = Play(move.Id);
        GUILayout.Label("空中收势 · 一键起跳、攻击与落地");
        foreach (var move in sword.moveCatalog.moves)
            if (move.kind == GreatswordMoveKind.Air || move.id == GreatswordDecisionTree.LaunchSlash)
                if (GUILayout.Button(move.id == GreatswordDecisionTree.AirUppercut
                    ? "空中上挑 → 下劈（自动近身）" : move.label + " · 起跳至收势")) message = Play(move.id);
        if (GUILayout.Button("退出试验，恢复原版"))
        {
            if (sword.IsReadyForMove && !animator.IsInTransition(0)) Dispose();
            else message = "请等这次动作结束后退出。";
        }
        return IsOpen;
    }

    /// <summary>在稳定站立时挂上验收动画和握剑修正。普通按钮和验收面板共用，返回非空时说明为何无法准备。</summary>
    public string Prepare(string id)
    {
        if (!sword.IsReadyForMove || sword.IsEnraging || animator.IsInTransition(0))
            return "请等当前动作结束后再试。";
        bool refreshAnimator = !Active;
        if (refreshAnimator)
        {
            var attack = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/SingleAttack.anim");
            var idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Idle.anim");
            carry = sword.PlayerModel.GetComponentInChildren<GreatswordShoulderCarry>();
            if (attack == null || idle == null || carry == null)
                return "试验尚未生成，请停止播放后使用 Tools → Enemy → 生成单刀收剑试验。";
            var additional = new Dictionary<string, AnimationClip>();
            foreach (var move in GroundSingles)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + move.Id + ".anim");
                if (clip == null) return "地面收剑试验尚未生成，请停止播放后使用 Tools → Enemy → 生成地面单段收剑验收。";
                additional.Add(move.Id, clip);
            }
            foreach (var move in GroundCombos)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + move.ClipId + ".anim");
                if (clip == null) return "连招收势尚未生成，请停止播放后使用 Tools → Enemy → 生成地面连招收剑验收。";
                additional.Add(move.ClipId, clip);
            }
            foreach (var move in AirRecoveries)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + move.Id + ".anim");
                if (clip == null) return "空中收势尚未生成，请停止播放后使用 Tools → Enemy → 生成空中落地收剑验收。";
                additional.Add(move.Id, clip);
            }
            foreach (string idWithGrip in AttackGripSources)
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/" + idWithGrip + "_AttackGrip.anim");
                if (clip == null) return "前段握剑修复尚未生成，请停止播放后使用 Tools → Enemy → 生成连招前段握剑修复。";
                additional.Add(idWithGrip, clip);
            }
            original = animator.runtimeAnimatorController;
            var sourceController = original is AnimatorOverrideController configured ? configured.runtimeAnimatorController : original;
            temporary = new AnimatorOverrideController(sourceController) { name = "收剑验收 " + Revision, hideFlags = HideFlags.HideAndDontSave };
            var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            temporary.GetOverrides(overrides);
            for (int i = 0; i < overrides.Count; i++)
            {
                var source = overrides[i].Key;
                if (source.name == "Combo_Attack_01_01") overrides[i] = new(source, attack);
                if (source.name == "Idle_Combat") overrides[i] = new(source, idle);
                if (additional.TryGetValue(source.name, out var replacement)) overrides[i] = new(source, replacement);
            }
            temporary.ApplyOverrides(overrides);
            carryEnabled = carry.enabled;
            // 先撤掉普通待机的手腕修正，再记录切回原控制器时要恢复的剑身姿势。
            carry.enabled = false;
            Bind(carry, temporary);
            previousBladePosition = blade.localPosition;
            previousPosition = carry.transform.localPosition;
            previousRotation = carry.transform.localRotation;
            var settings = new SerializedObject(carry);
            carry.transform.SetLocalPositionAndRotation(settings.FindProperty("gripOffset").vector3Value,
                settings.FindProperty("gripRotation").quaternionValue);
            animator.runtimeAnimatorController = temporary;
        }
        // 两段连斩使用独立的第一刀刀路，在原混合位置接第二刀；单刀继续用已经验收的收势副本。
        var originalFirst = Array.Find(temporary.runtimeAnimatorController.animationClips, clip => clip.name == "Combo_Attack_01_01");
        var first = id == "Combo_Attack_01_Two" ?
            AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/Combo_Attack_01_01_AttackGrip.anim") :
            AssetDatabase.LoadAssetAtPath<AnimationClip>(Folder + "/SingleAttack.anim");
        if (temporary[originalFirst] != first)
        {
            temporary[originalFirst] = first;
            refreshAnimator = true;
        }
        // 更换片段后先让 Ground 入场回调跑完。否则它会把随后提交的连斩标记清掉。
        if (refreshAnimator)
        {
            animator.Update(Time.fixedDeltaTime);
            RememberIdleGrip();
        }
        return null;
    }

    /// <summary>普通按钮借用覆盖器直到出招、收势和落地都结束，然后恢复原控制器。</summary>
    public void FinishManualAction()
    {
        if (!Active) return;
        if (IsOpen) return;
        if (sword.IsDead)
        {
            Dispose();
            return;
        }
        if (!sword.IsReadyForMove || animator.IsInTransition(0)) return;

        Dispose();
        // 恢复控制器后先进入原 Ground 状态，再允许下一次出招。
        animator.Update(Time.fixedDeltaTime);
    }

    /// <summary>进入独立验收面板并通过原动作控制器提交整套招式。</summary>
    public string Play(string id = "Combo_Attack_01_01")
    {
        string error = Prepare(id);
        if (error != null) return error;
        IsOpen = true;

        // 记录这个实际按钮准备提交的覆盖器，避免只看磁盘副本而误以为运行时已经使用。
        var loaded = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        temporary.GetOverrides(loaded);
        var report = new System.Text.StringBuilder($"{DateTime.Now:O} {Revision} 请求={id}\n");
        report.AppendLine("程序集=" + typeof(GreatswordRecoveryPreview).Module.ModuleVersionId);
        report.AppendLine("当前覆盖器=" + animator.runtimeAnimatorController.name + " 旧转剑启用=" + carry.enabled);
        foreach (var pair in loaded)
            if (pair.Value != null)
                report.AppendLine(pair.Key.name + " -> " + pair.Value.name + " | " + AssetDatabase.GetAssetPath(pair.Value));
        System.IO.File.WriteAllText("Logs/GreatswordRecoveryLoaded.txt", report.ToString());
        var catalogMove = Array.Find(sword.moveCatalog.moves, move => move.id == id);
        if (catalogMove != null && (catalogMove.kind == GreatswordMoveKind.Air || id == GreatswordDecisionTree.LaunchSlash))
        {
            // 上挑是近身招式。验收按钮自动摆玩家，正式决策与起跳距离规则不放宽。
            if (id == GreatswordDecisionTree.AirUppercut)
            {
                if (trackingTarget.actorController.IsDead || trackingTarget.actorController.IsExecuting)
                    return "玩家死亡或正在处决，暂时不能摆位；请恢复后再试。";
                float distance = Vector3.ProjectOnPlane(trackingTarget.transform.position - sword.transform.position, Vector3.up).magnitude;
                if (!GreatswordDecisionTree.IsInCloseAirRange(distance))
                    Object.FindAnyObjectByType<EnemyCombatB4Panel>().PositionPlayer(
                        sword.transform.position + Vector3.ProjectOnPlane(sword.PlayerModel.transform.forward, Vector3.up).normalized * 1.10f);
            }
            return sword.TryPreviewAirAction(id, trackingTarget.transform.position, trackingTarget)
                ? catalogMove.label + "：整套攻击后落地收剑。"
                : "当前未接受起跳请求，请等角色恢复行动；上挑需要近身且右手能攻击。";
        }
        string label = id == "Combo_Attack_01_01" ? "单刀" : Array.Find(GroundSingles, move => move.Id == id).Label ??
            Array.Find(GroundCombos, move => move.Id == id).Label;
        return sword.TryStartMove(id, comboTarget: trackingTarget)
            ? label + "收剑试验：最后伤害结束后回到肩后握姿。" : "当前未接受出招请求。";
    }

    /// <summary>退出试验或离开场景时恢复原控制器及剑显示，删除临时覆盖器。</summary>
    public void Dispose()
    {
        RestoreWrist();
        IsOpen = false;
        if (!Active) return;
        if (animator != null && animator.runtimeAnimatorController == temporary)
            animator.runtimeAnimatorController = original;
        if (carry != null)
        {
            blade.SetLocalPositionAndRotation(previousBladePosition, combatBladeRotation);
            carry.transform.SetLocalPositionAndRotation(previousPosition, previousRotation);
            carry.enabled = carryEnabled;
        }
        Object.Destroy(temporary);
        temporary = null;
    }
}
#endif
