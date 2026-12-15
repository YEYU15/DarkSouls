
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>依次在实际 Play 模式验证招式目录、条件、开窗和收尾。</summary>
[InitializeOnLoad]
public static class GreatswordPackCheck
{
    /// <summary>跨过 Play 模式程序集重载的检查标记。</summary>
    private const string Key = "GreatswordPackCheck";
    /// <summary>本次测试输出位置。</summary>
    private static string Report => SessionState.GetString(Key + "Report", "Evidence/B2/pack-play-check.txt");
    /// <summary>当前验收面板。</summary>
    private static GreatswordB2TestPanel panel;
    /// <summary>目录中当前检查的招式。</summary>
    private static int index;
    /// <summary>当前动作阶段的开始时间。</summary>
    private static float time;
    /// <summary>已经提交了当前条目的实际动作。</summary>
    private static bool submitted;
    /// <summary>累计采样到的碰撞开窗。</summary>
    private static int windows;
    /// <summary>上次采样时碰撞是否开启。</summary>
    private static bool wasOpen;
    /// <summary>本次动作是否进入了非地面或非空中等待状态。</summary>
    private static bool moved;
    /// <summary>运行期间发现的游戏错误。</summary>
    private static readonly List<string> Errors = new();

    /// <summary>登记 Play 状态变化。</summary>
    static GreatswordPackCheck() => EditorApplication.playModeStateChanged += OnMode;

    /// <summary>加载验收场景并运行检查。</summary>
    public static void Run()
    {
        int selected = System.Array.IndexOf(Environment.GetCommandLineArgs(), "-executionVariant");
        int variant = selected < 0 ? 0 : int.Parse(Environment.GetCommandLineArgs()[selected + 1]);
        SessionState.SetInt(Key + "Index", variant == 0 ? 0 : 17 + variant);
        SessionState.SetString(Key + "Report", variant == 0 ? "Evidence/B2/pack-play-check.txt" : $"Evidence/B2/execution-{variant}.txt");
        File.WriteAllText(Report, "");
        EditorSceneManager.OpenScene(GreatswordB2Build.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>开始采样并按报告返回退出码。</summary>
    private static void OnMode(PlayModeStateChange mode)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            panel = null;
            index = SessionState.GetInt(Key + "Index", 0);
            Errors.Clear();
            EditorApplication.update += Tick;
            Application.logMessageReceived += Log;
        }
        if (mode == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Key);
            EditorApplication.Exit(File.ReadAllText(Report).Contains("PASS ALL") ? 0 : 1);
        }
    }

    /// <summary>记录运行异常。</summary>
    private static void Log(string message, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Assert || type == LogType.Exception) &&
            !stack.Contains("UnityEditor.Search.SearchDatabase")) Errors.Add(message);
    }

    /// <summary>等待当前招式执行结束并继续下一项。</summary>
    private static void Tick()
    {
        try
        {
            if (panel == null)
            {
                panel = UnityEngine.Object.FindAnyObjectByType<GreatswordB2TestPanel>();
                time = Time.time;
                return;
            }
            var actor = panel.swordsman;
            if (actor.Actor.weaponManager == null || Time.time - time < 0.1f) return;
            if (index >= actor.moveCatalog.moves.Length)
            {
                Require(Errors.Count == 0, string.Join(" | ", Errors));
                Finish(true);
                return;
            }

            var move = actor.moveCatalog.moves[index];
            bool isAir = actor.CheckState("GreatswordAirReady") && !actor.animator.IsInTransition(0);
            var target = (GreatswordEnemyController)panel.target.actorController;
            if (!submitted)
            {
                // 上挑已经记完伤害窗，等它预选的下劈结束后再验证下一招。
                if (actor.UsedAirUppercut && !actor.IsReadyForMove)
                {
                    Require(Time.time - time < 5f, "空中上挑接下劈后未落地");
                    return;
                }

                if (move.kind == GreatswordMoveKind.Air && !isAir)
                {
                    if (actor.IsReadyForMove)
                    {
                        Require(!actor.TryStartMove(move.id), "地面拒绝空中动作");
                        Require(actor.TryStartJump(), "起跳");
                    }
                    Require(Time.time - time < 5f, "未进入空中等待");
                    return;
                }
                if (move.kind != GreatswordMoveKind.Air && !actor.IsReadyForMove)
                {
                    if (isAir) actor.TryLand();
                    Require(Time.time - time < 5f, "未返回地面");
                    return;
                }

                if (move.id == GreatswordDecisionTree.GroundBuff)
                {
                    actor.Actor.stateManager.HP = actor.Actor.stateManager.MaxHP * 0.49f;
                    // 强化由控制器自动起播。记录该招后再检查无伤害窗和强化结果。
                    time = Time.time;
                    submitted = true;
                    windows = 0;
                    wasOpen = false;
                    moved = false;
                    return;
                }
                if (move.kind == GreatswordMoveKind.Counter)
                {
                    Require(!actor.TryStartMove(move.id), "未弹反时拒绝反击");
                    actor.ArmCounter();
                }
                if (move.kind == GreatswordMoveKind.Execution)
                {
                    if (!target.IsBuffed)
                    {
                        // 等假人走完半血转换，给处决验收留出可以击杀的站位。
                        var health = target.Actor.stateManager;
                        health.HP = health.MaxHP * 0.5f;
                        Require(Time.time - time < 5f, "处决假人半血强化未完成");
                        return;
                    }

                    Require(!actor.TryStartMove(move.id, target), "目标生命值未进入处决范围");
                    panel.PrepareExecution();
                }
                else if (isAir)
                {
                    if (move.id.StartsWith("Attack_Air_to_Floor", StringComparison.Ordinal))
                    {
                        var point = actor.transform.TransformPoint(new Vector3(.35f, 0f, 1.15f));
                        point.y = 0f;
                        panel.target.transform.position = point;
                        panel.target.stateManager.HP = panel.target.stateManager.MaxHP;
                        Physics.SyncTransforms();
                    }
                    else
                    {
                        var offset = move.id switch
                        {
                            "Attack_Up_Air_To_Air" => new Vector3(-.72f, .4f, 1.23f),
                            "Dash_Air_Attack" => new Vector3(1.1f, .5f, -.35f),
                            _ => new Vector3(.55f, .2f, 1.15f)
                        };
                        panel.PlaceAirTarget(offset);
                    }
                }
                else
                {
                    panel.Arrange(0);
                    if (move.id == "Attack_Up" || move.id == "Attack_Up_Floor_To_Air")
                    {
                        panel.target.transform.position = new Vector3(-.75f, 0f, 1.15f);
                        Physics.SyncTransforms();
                    }
                    panel.target.stateManager.HP = panel.target.stateManager.MaxHP;
                }
                Require(actor.TryStartMove(move.id, target), $"接受 {move.id}");
                time = Time.time;
                submitted = true;
                windows = 0;
                wasOpen = false;
                moved = false;
                return;
            }

            var sword = actor.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<BoxCollider>();
            if (sword.enabled && !wasOpen) windows++;
            wasOpen = sword.enabled;
            moved |= !actor.IsReadyForMove && !isAir;
            Require(Time.time - time < 8f, $"{move.id} 未结束");
            if (!moved || actor.IsExecuting || (!actor.IsReadyForMove && !isAir)) return;
            Require(!sword.enabled, $"{move.id} 结束后关窗");
            if (move.kind == GreatswordMoveKind.Execution)
            {
                Require(target.IsDead && panel.target.stateManager.HP == 0, $"{move.id} 成对播放并结算");
                File.AppendAllText(Report, move.id + " PASS\n");
                // 处决检查使用独立进程逐项运行，致死后无需复活来重试其他项目。
                Require(Errors.Count == 0, string.Join(" | ", Errors));
                Finish(true);
                return;
            }
            if (move.id.StartsWith("Buff", StringComparison.Ordinal))
                Require(windows == 0 && (float)typeof(GreatswordEnemyController).GetProperty("GreatswordDamageMultiplier", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(actor) > 1f, "强化触发且没有伤害窗");
            else
                Require(windows > 0, $"{move.id} 未检测到伤害窗");
            File.AppendAllText(Report, $"{move.id} PASS windows={windows} targetHP={panel.target.stateManager.HP:F0}\n");
            index++;
            submitted = false;
            time = Time.time;
        }
        catch (Exception e)
        {
            File.AppendAllText(Report, e + "\n");
            Finish(false);
        }
    }

    /// <summary>为失败条件提供可定位的信息。</summary>
    private static void Require(bool value, string name)
    {
        if (!value) throw new InvalidOperationException(name);
    }

    /// <summary>结束自动检查。</summary>
    private static void Finish(bool passed)
    {
        if (passed) File.AppendAllText(Report, "PASS ALL\n");
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        EditorApplication.ExitPlaymode();
    }
}

