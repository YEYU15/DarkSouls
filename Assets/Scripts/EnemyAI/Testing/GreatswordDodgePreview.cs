#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>在编辑器游玩时，用临时动画层比较四个侧闪素材，退出时还原角色控制器。</summary>
public sealed class GreatswordDodgePreview : IDisposable
{
    /// <summary>导入的四个原地动画所在目录。</summary>
    public const string Pack = "Assets/ThirdParty/VanillaLoopStudio/RollDodgeDashSet/Art/Animations/InPlace/Mannequin/";

    /// <summary>临时预览层使用的左右 JumpDodge 素材。Dash 由大剑兵 Animator 播放。</summary>
    private static readonly string[] Names = {
        "JumpDodge/A_INP_JumpDodge_IdleFwdLt_90", "JumpDodge/A_INP_JumpDodge_IdleFwdRt_90"
    };

    /// <summary>四个候选动作在面板上的名称。</summary>
    private static readonly string[] Labels = { "Dash 左", "Dash 右", "JumpDodge 左", "JumpDodge 右" };

    /// <summary>负责可行动检查及带碰撞水平位移的大剑兵。</summary>
    private readonly GreatswordEnemyController sword;

    /// <summary>角色模型上的动画播放器。</summary>
    private readonly Animator animator;

    /// <summary>试玩前的控制器引用，销毁预览时恢复。</summary>
    private RuntimeAnimatorController original;

    /// <summary>仅存在于本次游玩的控制器副本，原有状态机只读。</summary>
    private AnimatorController temporary;

    /// <summary>新建的预览状态机，不写入项目资产。</summary>
    private AnimatorStateMachine machine;

    /// <summary>左右 JumpDodge 剪辑，用于计算完整播放时间。</summary>
    private AnimationClip[] clips;

    /// <summary>新建预览层的索引。</summary>
    private int layer;

    /// <summary>只影响候选预览的播放倍速，保留原速方便观察脚步。</summary>
    private float speed = 1f;

    /// <summary>本次预览开始的游戏时间。</summary>
    private float started;

    /// <summary>本次预览的完整时长，包含动画结束前的落脚。</summary>
    private float duration;

    /// <summary>是否正在用候选动画覆盖身体姿势。</summary>
    private bool playing;

    /// <summary>绑定场景中的大剑兵，首次点击按钮时才创建临时动画层。</summary>
    public GreatswordDodgePreview(GreatswordEnemyController controller)
    {
        sword = controller;
        animator = sword.PlayerModel.GetComponent<Animator>();
    }

    /// <summary>显示速度调节和四个动作按钮，只由手动控制面板调用。</summary>
    public void Draw(ref string message)
    {
        GUILayout.Label($"素材对比 · 播放速度 {speed:0.00} 倍");
        speed = GUILayout.HorizontalSlider(speed, .5f, 2f);
        for (int row = 0; row < 2; row++)
        {
            GUILayout.BeginHorizontal();
            for (int i = row * 2; i < row * 2 + 2; i++)
                if (GUILayout.Button(Labels[i])) message = Play(i);
            GUILayout.EndHorizontal();
        }
        GUILayout.Label("均横移 1.5 米；JumpDodge 先预览姿势，不增加无敌或空中攻击。");
    }

    /// <summary>检查可行动状态，播放指定候选，并用现有侧闪入口执行快速水平位移。</summary>
    private string Play(int index)
    {
        if (!sword.IsReadyForMove || sword.IsEnraging) return "当前无法预览，请等动作结束。";
        int side = index % 2 == 0 ? -1 : 1;
        if (index < 2)
            return sword.TryStartDash(side, speed) ? Labels[index] : "当前无法预览 Dash。";

        if (temporary == null && !Initialize()) return "素材尚未准备好，请等 Unity 导入完成后重试。";
        int clipIndex = index - 2;
        duration = clips[clipIndex].length / speed;
        Vector3 direction = sword.PlayerModel.transform.right * side;
        // 先留出短暂蹬地，再快速移动。余下时间只播放收腿和落脚，不继续滑行。
        if (!sword.TryStartSidestep(direction, duration, .20f / speed, .05f / speed))
            return "当前无法预览，请等动作结束。";
        animator.SetFloat("DodgePreviewSpeed", speed);
        animator.Play("Candidate" + clipIndex, layer, 0f);
        animator.SetLayerWeight(layer, 0f);
        started = Time.time;
        playing = true;
        return Labels[index] + $" · 完整动画 {duration:0.00} 秒，实际位移 {(.20f / speed):0.00} 秒";
    }

    /// <summary>加载 Humanoid 剪辑，复制控制器并增加独立预览层，不保存或修改原状态机。</summary>
    private bool Initialize()
    {
        clips = Names.Select(name => AssetDatabase.LoadAllAssetsAtPath(Pack + name + ".fbx")
            .OfType<AnimationClip>().FirstOrDefault(clip => !clip.name.StartsWith("__preview__"))).ToArray();
        if (clips.Any(clip => clip == null || !clip.isHumanMotion || clip.length <= 0f)) return false;
        original = animator.runtimeAnimatorController;
        var source = original is AnimatorOverrideController configured ? configured.runtimeAnimatorController : original;
        if (!(source is AnimatorController controller)) return false;
        var floats = animator.parameters.Where(p => p.type == AnimatorControllerParameterType.Float)
            .ToDictionary(p => p.name, p => animator.GetFloat(p.name));
        var bools = animator.parameters.Where(p => p.type == AnimatorControllerParameterType.Bool)
            .ToDictionary(p => p.name, p => animator.GetBool(p.name));
        var ints = animator.parameters.Where(p => p.type == AnimatorControllerParameterType.Int)
            .ToDictionary(p => p.name, p => animator.GetInteger(p.name));

        temporary = Object.Instantiate(controller);
        temporary.name = controller.name + "（运行时闪身素材预览）";
        temporary.hideFlags = HideFlags.HideAndDontSave;
        machine = new AnimatorStateMachine { name = "闪身素材预览", hideFlags = HideFlags.HideAndDontSave };
        for (int i = 0; i < clips.Length; i++)
        {
            var state = machine.AddState("Candidate" + i);
            state.motion = clips[i];
            state.speedParameter = "DodgePreviewSpeed";
            state.speedParameterActive = true;
        }
        temporary.AddParameter("DodgePreviewSpeed", AnimatorControllerParameterType.Float);
        layer = temporary.layers.Length;
        temporary.AddLayer(new AnimatorControllerLayer {
            name = "闪身素材预览", stateMachine = machine,
            defaultWeight = 0f, blendingMode = AnimatorLayerBlendingMode.Override
        });
        animator.runtimeAnimatorController = temporary;
        foreach (var value in floats) animator.SetFloat(value.Key, value.Value);
        foreach (var value in bools) animator.SetBool(value.Key, value.Value);
        foreach (var value in ints) animator.SetInteger(value.Key, value.Value);
        animator.Update(0f);
        return true;
    }

    /// <summary>淡入淡出候选姿势，受击或死亡中断侧闪时立即让原状态机接管身体。</summary>
    public void Tick()
    {
        if (!playing) return;
        float elapsed = Time.time - started;
        if (!sword.IsSidestepping || elapsed >= duration)
        {
            animator.SetLayerWeight(layer, 0f);
            playing = false;
            Dispose();
            return;
        }
        animator.SetLayerWeight(layer, Mathf.Clamp01(Mathf.Min(elapsed / .05f, (duration - elapsed) / .08f)));
    }

    /// <summary>退出验收场景时恢复原控制器，释放本次游玩创建的临时对象。</summary>
    public void Dispose()
    {
        if (temporary == null) return;
        if (animator != null && animator.runtimeAnimatorController == temporary)
            animator.runtimeAnimatorController = original;
        foreach (var state in machine.states) Object.Destroy(state.state);
        Object.Destroy(machine);
        Object.Destroy(temporary);
        temporary = null;
    }
}
#endif
