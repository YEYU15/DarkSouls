
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>在 Play 模式检查大剑兵攻击、受击打断、贴墙和死亡。</summary>
[InitializeOnLoad]
public static class GreatswordB2Verify
{
    /// <summary>跨过进入 Play 模式时的程序集重载保存运行标志。</summary>
    private const string RunKey = "GreatswordB2Verify";

    /// <summary>保存检查结果供开发记录引用。</summary>
    private const string Report = "Evidence/B2/expanded-play-check.txt";

    /// <summary>当前检查开始的游戏时间。</summary>
    private static float started;

    /// <summary>当前检查的顺序位置。</summary>
    private static int step;

    /// <summary>本次 Play 模式中的手动测试面板。</summary>
    private static GreatswordB2TestPanel panel;

    /// <summary>本次攻击前的目标血量。</summary>
    private static float healthBefore;

    /// <summary>本次攻击前的大剑兵根位置。</summary>
    private static Vector3 positionBefore;

    /// <summary>测试是否已调用某一步的动作。</summary>
    private static bool triggered;

    /// <summary>取消攻击前记录的角色位置。</summary>
    private static Vector3 interruptedAt;

    /// <summary>暂停前记下的动作时间。</summary>
    private static float pausedTime;

    /// <summary>暂停前的现实时间。</summary>
    private static double pausedAt;

    /// <summary>记录攻击窗首次打开和最后一个物理采样时的状态。</summary>
    private static bool sawWindow;

    /// <summary>本次连斩已进入第二刀。</summary>
    private static bool sawSecond;

    /// <summary>记录检查期间出现的运行错误。</summary>
    private static readonly List<string> errors = new List<string>();

    /// <summary>登记 Play 模式开始和结束的通知。</summary>
    static GreatswordB2Verify()
    {
        EditorApplication.playModeStateChanged += OnMode;
    }

    /// <summary>打开测试场景并启动真实的物理更新。</summary>
    public static void Run()
    {
        File.WriteAllText(Report, "");
        EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        SessionState.SetBool(RunKey, true);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>进入 Play 后开始轮询，退出后将检查结果传给 Unity 进程退出码。</summary>
    private static void OnMode(PlayModeStateChange mode)
    {
        if (!SessionState.GetBool(RunKey, false)) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            step = 0;
            panel = null;
            EditorApplication.update += Tick;
            Application.logMessageReceived += RecordError;
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(RunKey);
            EditorApplication.Exit(File.ReadAllText(Report).Contains("PASS ALL") ? 0 : 1);
        }
    }

    /// <summary>记录运行错误供结束时检查。</summary>
    private static void RecordError(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Assert && type != LogType.Exception) return;
        if (stack.Contains("UnityEditor.Search.SearchDatabase.GetDefaultSearchDatabase"))
        {
            Write("编辑器 Search 索引异常，已确认堆栈只经过 UnityEditor.Search");
            return;
        }
        errors.Add(message);
    }

    /// <summary>按正常的输入、动画事件、物理和伤害路径验证测试场景。</summary>
    private static void Tick()
    {
        try
        {
            if (panel == null)
            {
                panel = UnityEngine.Object.FindAnyObjectByType<GreatswordB2TestPanel>();
                if (panel.swordsmanActor.weaponManager == null) { panel = null; return; }
                panel.target.stateManager.MaxHP = 200f;
                panel.target.stateManager.HP = 200f;
                panel.RequestStep();
                StartStep();
                return;
            }

            var attacker = panel.swordsman;
            var defender = panel.target.stateManager;
            var sword = panel.swordsmanActor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
            float age = Time.time - started;
            sawWindow |= sword.enabled;
            sawSecond |= attacker.CheckState("GreatswordComboSecond");

            switch (step)
            {
                case 0:
                    if (age < 0.18f) return;
                    Require(attacker.IsInGroundState() && attacker.transform.position.z > 0.12f, "地面状态前进");
                    Write($"手动前进 {attacker.transform.position.z:F3} 米，接第一刀");
                    StartAttack(0, false);
                    break;
                case 1:
                    if (age < 2.4f) return;
                    Require(attacker.IsInGroundState() && !sword.enabled && sawWindow, "攻击回到地面并关闭伤害");
                    Require(Mathf.Approximately(defender.HP, healthBefore - 20f), $"实际命中一次，当前血量 {defender.HP}，位置 {attacker.transform.position}");
                    Write($"正面命中扣 20 HP，单次攻击位移 {attacker.transform.position.z - positionBefore.z:F3} 米");
                    StartAttack(1);
                    break;
                case 2:
                    if (age < 2.4f) return;
                    Require(defender.HP == healthBefore && !sword.enabled && sawWindow, $"空挥无伤害，血量 {defender.HP}/{healthBefore}，窗口 {sawWindow}/{sword.enabled}，假人位置 {panel.target.transform.position}");
                    Write("空挥无伤害");
                    StartAttack(2);
                    break;
                case 3:
                    if (age < 2.4f) return;
                    Require(defender.HP == healthBefore && !sword.enabled && sawWindow, "隔墙无伤害");
                    Require(attacker.transform.position.z < 0.65f, $"墙前刚体停止，当前位置 {attacker.transform.position}");
                    Write($"贴墙出刀停在墙前 {attacker.transform.position.z:F3} 米，目标血量不变");
                    StartAttack(0);
                    break;
                case 4:
                    if (age < 0.15f) return;
                    if (!triggered)
                    {
                        interruptedAt = attacker.transform.position;
                        panel.StrikeSwordsman(false);
                        Require(!sword.enabled, "受击立即关闭伤害");
                        triggered = true;
                    }
                    if (age < 1.3f) return;
                    Require(!sawWindow && !sword.enabled && defender.HP == healthBefore, "前摇受击取消旧伤害");
                    Require(Vector3.Distance(interruptedAt, attacker.transform.position) < 0.10f, "前摇受击停止旧位移");
                    Require(attacker.IsInGroundState(), "受击后可恢复操作");
                    Write("前摇受击后未开伤害窗，位移停止并回到待机");
                    StartAttack(1);
                    break;
                case 5:
                    if (!triggered)
                    {
                        if (!sword.enabled && age < 0.5f) return;
                        Require(sword.enabled, "进入有效挥砍帧");
                        interruptedAt = attacker.transform.position;
                        panel.StrikeSwordsman(false);
                        Require(!sword.enabled, "有效帧受击立即关闭伤害");
                        triggered = true;
                    }
                    if (age < 1.4f) return;
                    Require(!sword.enabled && Vector3.Distance(interruptedAt, attacker.transform.position) < 0.1f, "挥刀受击清理位移");
                    Write("有效帧受击立即关闭剑刃碰撞");
                    StartAttack(1);
                    break;
                case 6:
                    if (!triggered)
                    {
                        if (age < 0.16f) return;
                        triggered = true;
                        Time.timeScale = 0f;
                        pausedTime = attacker.animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
                        pausedAt = EditorApplication.timeSinceStartup;
                        interruptedAt = attacker.transform.position;
                    }
                    if (Time.timeScale == 0f)
                    {
                        if (EditorApplication.timeSinceStartup - pausedAt < 0.2) return;
                        Require(Vector3.Distance(interruptedAt, attacker.transform.position) < 0.01f &&
                            Mathf.Abs(pausedTime - attacker.animator.GetCurrentAnimatorStateInfo(0).normalizedTime) < 0.005f &&
                            !attacker.TryStartGreatswordAttack(), "暂停期间状态和位置冻结");
                        Time.timeScale = 1f;
                        return;
                    }
                    if (age < 2.4f) return;
                    Require(sawWindow && attacker.IsInGroundState(), "恢复后完成原攻击");
                    Write("暂停期间冻结，恢复后完成同一攻击");
                    panel.Arrange(0);
                    healthBefore = defender.HP;
                    Require(attacker.TryStartGreatswordCombo(), "接受两段连斩请求");
                    step++;
                    StartStep();
                    break;
                case 7:
                    if (age < 2.75f) return;
                    Require(sawSecond && attacker.IsInGroundState() && !sword.enabled, "连斩接入第二刀并收招");
                    Require(defender.HP == healthBefore - 40f,
                        $"连斩的各刀只结算一次，当前目标 HP {defender.HP}/{healthBefore}");
                    Write($"连斩完成两段，目标扣血 {healthBefore - defender.HP}");
                    panel.Arrange(3);
                    healthBefore = defender.HP;
                    positionBefore = attacker.transform.position;
                    Require(attacker.TryStartGreatswordRush(), "接受奔袭斩请求");
                    step++;
                    StartStep();
                    break;
                case 8:
                    if (age < 2.15f) return;
                    Require(sawWindow && attacker.IsInGroundState() && !sword.enabled, "奔袭斩开窗并收招");
                    Require(attacker.transform.position.z - positionBefore.z > 1.8f, "奔袭斩覆盖中距离");
                    Require(defender.HP == healthBefore - 20f, $"奔袭斩命中中距离目标，当前目标 HP {defender.HP}/{healthBefore}");
                    Write($"奔袭斩命中，前移 {attacker.transform.position.z - positionBefore.z:F3} 米");
                    panel.Arrange(0);
                    healthBefore = defender.HP;
                    Require(attacker.TryStartGreatswordCombo(), "接受打断测试的连斩请求");
                    step++;
                    StartStep();
                    break;
                case 9:
                    if (age < 0.13f) return;
                    if (!triggered)
                    {
                        panel.StrikeSwordsman(false);
                        triggered = true;
                    }
                    if (age < 2.7f) return;
                    Require(!sawSecond && !sawWindow && defender.HP == healthBefore && attacker.IsInGroundState(),
                        "第一刀前摇被打断后取消整个连斩");
                    Write("连斩前摇受击后，第二刀未播放，目标血量不变");
                    panel.Arrange(2);
                    healthBefore = defender.HP;
                    Require(attacker.TryStartGreatswordRush(), "接受墙前奔袭斩请求");
                    step++;
                    StartStep();
                    break;
                case 10:
                    if (age < 2.15f) return;
                    Require(sawWindow && attacker.IsInGroundState() && !sword.enabled && defender.HP == healthBefore &&
                        attacker.transform.position.z < 0.65f, "奔袭斩在墙前停止，墙后目标未受伤");
                    Write($"奔袭斩停在墙前 {attacker.transform.position.z:F3} 米，目标血量不变");
                    StartAttack(0);
                    break;
                case 11:
                    if (age < 0.14f) return;
                    if (!triggered)
                    {
                        interruptedAt = attacker.transform.position;
                        panel.StrikeSwordsman(true);
                        Require(attacker.IsDead && !sword.enabled, "致死取消旧伤害");
                        triggered = true;
                    }
                    if (age < 3.3f) return;
                    Require(attacker.CheckState("Die") && !sword.enabled && defender.HP == healthBefore &&
                        !attacker.TryStartGreatswordAttack() && Vector3.Distance(interruptedAt, attacker.transform.position) < 0.1f, "死亡保留末帧并停止旧攻击");
                    Require(errors.Count == 0, "运行错误 " + string.Join(" | ", errors.Distinct()));
                    Write("致死打断后停在死亡状态，旧攻击无伤害和位移");
                    End(true);
                    break;
            }
        }
        catch (Exception e)
        {
            Write(e.ToString());
            End(false);
        }
    }

    /// <summary>重置计时、伤害窗口和受击触发记录。</summary>
    private static void StartStep()
    {
        started = Time.time;
        triggered = false;
        sawWindow = false;
        sawSecond = false;
    }

    /// <summary>摆好目标，记录基线，并从正式动作入口请求一次攻击。</summary>
    private static void StartAttack(int layout, bool arrange = true)
    {
        if (arrange) panel.Arrange(layout);
        healthBefore = panel.target.stateManager.HP;
        positionBefore = panel.swordsman.transform.position;
        Require(panel.swordsman.TryStartGreatswordAttack(), "动作入口接受手动攻击");
        step++;
        StartStep();
    }

    /// <summary>检查失败时记录断言和现场信息。</summary>
    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException($"步骤 {step}：{message}");
    }

    /// <summary>追加阶段验证结果。</summary>
    private static void Write(string message) => File.AppendAllText(Report, message + "\n");

    /// <summary>完成运行检查并恢复时间倍率。</summary>
    private static void End(bool passed)
    {
        Time.timeScale = 1f;
        if (passed) Write("PASS ALL");
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= RecordError;
        EditorApplication.ExitPlaymode();
    }
}

