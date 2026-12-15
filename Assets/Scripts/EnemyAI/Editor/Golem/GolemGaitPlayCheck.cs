using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>使用 B3 实体石像检查前走、左右横移、停步和攻击时的脚步参数。</summary>
[InitializeOnLoad]
public static class GolemGaitPlayCheck
{
    /// <summary>在程序集重新加载期间保留状态。1 表示检查中或失败，2 表示通过。</summary>
    private const string SessionKey = "GolemGaitPlayCheck";
    /// <summary>记录测试开始的非游戏时钟，避免状态异常时无限等待。</summary>
    private static double started;
    /// <summary>当前步骤的开始时间。</summary>
    private static float phaseStarted;
    /// <summary>当前验证的动作索引。</summary>
    private static int phase;
    /// <summary>本步骤开始时石像所在的位置。</summary>
    private static Vector3 origin;
    /// <summary>测试场景中的石像控制器。</summary>
    private static GolemEnemyController golem;
    /// <summary>B3 原有的手动验收面板。</summary>
    private static GolemTestPanel panel;
    /// <summary>当前检查启动后收到的运行期错误。</summary>
    private static string runtimeError;

    /// <summary>订阅 Play 模式通知，支持批处理在重新加载程序集后恢复检查。</summary>
    static GolemGaitPlayCheck() => EditorApplication.playModeStateChanged += PlayModeChanged;

    /// <summary>打开既有 B3 场景并开始实际 Play 检查。</summary>
    public static void Run()
    {
        if (!Application.isBatchMode)
            throw new InvalidOperationException("此检查只用于 Unity 批处理。");
        EditorSceneManager.OpenScene(GolemB3Setup.ScenePath);
        SessionState.SetInt(SessionKey, 1);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>进入 Play 后开始驱动场景，退出 Play 后按检查结果结束批处理。</summary>
    private static void PlayModeChanged(PlayModeStateChange state)
    {
        int status = SessionState.GetInt(SessionKey, 0);
        if (status == 0) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            started = EditorApplication.timeSinceStartup;
            phase = 0;
            runtimeError = null;
            Application.logMessageReceived += CaptureError;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseInt(SessionKey);
            EditorApplication.Exit(status == 2 ? 0 : 1);
        }
    }

    /// <summary>收集测试期间的游戏错误。</summary>
    private static void CaptureError(string message, string trace, LogType type)
    {
        if ((type is LogType.Exception or LogType.Error or LogType.Assert) &&
            !trace.Contains("UnityEditor.Search.SearchDatabase")) runtimeError ??= message;
    }

    /// <summary>依次走过前进、横移、停步和攻击，再检查攻击收尾。</summary>
    private static void Tick()
    {
        try
        {
            if (runtimeError != null) throw new InvalidOperationException(runtimeError);
            if (EditorApplication.timeSinceStartup - started > 30)
                throw new InvalidOperationException($"脚步检查阶段 {phase} 超时");
            if (phase == 0)
            {
                panel = UnityEngine.Object.FindAnyObjectByType<GolemTestPanel>();
                if (panel == null || !panel.golem.IsReady || panel.golem.animator.IsInTransition(0)) return;
                golem = panel.golem;
                panel.Place(new Vector3(4f, 0f, 4f));
                panel.enabled = false;
                Next();
                return;
            }

            float elapsed = Time.time - phaseStarted;
            if (phase <= 3)
            {
                var direction = phase == 1 ? Vector3.forward : phase == 2 ? Vector3.left : Vector3.right;
                golem.SetMove(direction);
                if (elapsed < 0.42f) return;
                var animator = golem.animator;
                Require(Vector3.Dot(golem.transform.position - origin, direction) > 0.12f, "刚体按输入移动");
                Require(phase == 1
                    ? animator.GetFloat("Forward") > 0.65f && Mathf.Abs(animator.GetFloat("Right")) < 0.15f
                    : animator.GetFloat("Right") * direction.x > 0.65f && Mathf.Abs(animator.GetFloat("Forward")) < 0.15f,
                    "脚步匹配运动方向");
                Debug.Log($"GOLEM GAIT phase={phase} f={animator.GetFloat("Forward"):F2} r={animator.GetFloat("Right"):F2}");
                golem.SetMove(Vector3.zero);
                Next();
                return;
            }

            if (phase == 4)
            {
                if (elapsed < 0.42f) return;
                Require(Mathf.Abs(golem.animator.GetFloat("Right")) < 0.1f, "停步后横移混合降到零附近");
                Require(panel.target.stateManager.HP == panel.target.stateManager.MaxHP, "远处目标在走位期间保持满血");
                panel.Place(GolemTestPanel.AttackTarget("atk_ground02"));
                Require(golem.TryStartMove("atk_ground02", panel.target), "待机后接受双手砸地");
                Next();
                return;
            }

            if (phase == 5 && elapsed >= 0.1f && golem.IsInAttackState())
            {
                Require(Mathf.Abs(golem.animator.GetFloat("Forward")) < 0.01f &&
                    Mathf.Abs(golem.animator.GetFloat("Right")) < 0.01f, "攻击时脚步参数清零");
                Next();
            }
            else if (phase == 6 && golem.IsReady && !golem.animator.IsInTransition(0))
            {
                Require(panel.target.stateManager.HP < panel.target.stateManager.MaxHP, "双手砸地命中近处目标");
                Finish(true, $"GOLEM GAIT PASS: forward, left, right, idle, attack, return to ground; targetHP={panel.target.stateManager.HP}");
            }
        }
        catch (Exception e)
        {
            Finish(false, e.ToString());
        }
    }

    /// <summary>开始下一个步骤，记录它的初始位置和时间。</summary>
    private static void Next()
    {
        origin = golem.transform.position;
        phaseStarted = Time.time;
        phase++;
    }

    /// <summary>检查失败时给出可定位的说明。</summary>
    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException($"阶段 {phase}：{description}");
    }

    /// <summary>结束测试，注销回调并退出 Play 模式。</summary>
    private static void Finish(bool passed, string message)
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= CaptureError;
        if (passed) Debug.Log(message);
        else Debug.LogError(message);
        SessionState.SetInt(SessionKey, passed ? 2 : 1);
        EditorApplication.ExitPlaymode();
    }
}
