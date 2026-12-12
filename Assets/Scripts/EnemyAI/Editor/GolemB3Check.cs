using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>检查石像攻击、韧性打断及全部动作的收尾。</summary>
[InitializeOnLoad]
public static class GolemB3Check
{
    /// <summary>跨程序集重载的检查标记。</summary>
    private const string Key = "GolemB3Check";
    /// <summary>输出检查结果。</summary>
    private const string Report = "Evidence/B3/play-check.txt";
    /// <summary>验收场景面板。</summary>
    private static GolemTestPanel panel;
    /// <summary>当前验证阶段。</summary>
    private static int step;
    /// <summary>当前素材招式编号。</summary>
    private static int index;
    /// <summary>阶段起始时间。</summary>
    private static float started;
    /// <summary>是否已经进入非待机状态。</summary>
    private static bool moved;
    /// <summary>是否检测到拳脚开窗或投石。</summary>
    private static bool opened;
    /// <summary>是否已执行本阶段的输入。</summary>
    private static bool issued;
    /// <summary>记录运行时错误。</summary>
    private static readonly List<string> Errors = new();

    /// <summary>登记 Play 状态通知。</summary>
    static GolemB3Check() => EditorApplication.playModeStateChanged += OnMode;

    /// <summary>打开场景并开始检查。</summary>
    public static void Run()
    {
        File.WriteAllText(Report, "");
        EditorSceneManager.OpenScene(GolemB3Setup.ScenePath);
        SessionState.SetBool(Key, true);
        EditorApplication.EnterPlaymode();
    }

    /// <summary>进入 Play 后执行测试，结束后依据报告退出。</summary>
    private static void OnMode(PlayModeStateChange mode)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (mode == PlayModeStateChange.EnteredPlayMode)
        {
            panel = null;
            step = 0;
            index = 0;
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

    /// <summary>忽略编辑器搜索模块，记录游戏错误。</summary>
    private static void Log(string message, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Assert || type == LogType.Exception) &&
            !stack.Contains("UnityEditor.Search.SearchDatabase")) Errors.Add(message);
    }

    /// <summary>验证韧性、攻击、辅助动作和死亡。</summary>
    private static void Tick()
    {
        try
        {
            if (panel == null)
            {
                panel = UnityEngine.Object.FindAnyObjectByType<GolemTestPanel>();
                started = Time.time;
                return;
            }
            var boss = panel.golem;
            float elapsed = Time.time - started;
            if (elapsed < .13f) return;
            bool hitbox = Array.Exists(boss.strikeParts, part => part.enabled);
            opened |= hitbox || UnityEngine.Object.FindAnyObjectByType<GolemStone>() != null;
            moved |= !boss.IsInGroundState();
            Require(elapsed < 11f, $"阶段 {step}，招式 {index} 超时");
            switch (step)
            {
                case 0:
                    if (!boss.IsReady || boss.animator.IsInTransition(0)) return;
                    panel.Place(new Vector3(.25f, 0f, 1.7f));
                    Require(boss.TryStartMove("atk_ground02"), "接受双手砸地");
                    Next();
                    break;
                case 1:
                    if (!issued)
                    {
                        panel.Hit(20f);
                        Require(boss.Poise == 20f && !boss.IsStaggered, "未满时受击不打断");
                        issued = true;
                    }
                    if (!boss.IsReady || boss.animator.IsInTransition(0)) return;
                    Require(opened && panel.target.stateManager.HP < panel.target.stateManager.MaxHP, "砸地实际命中");
                    Write("未满韧性时受击继续砸地，假人扣血");
                    panel.Hit(40f);
                    Require(boss.Poise == boss.PoiseLimit && !boss.IsStaggered, "地面打满后保留机会");
                    panel.Place(new Vector3(.25f, 0f, 1.7f));
                    Require(boss.TryStartMove("atk_ground02"), "再次接受砸地");
                    Next();
                    break;
                case 2:
                    if (!issued)
                    {
                        panel.Hit(20f);
                        Require(boss.IsStaggered && boss.Poise == 0f, "攻击中耗用一次满韧性");
                        Require(!Array.Exists(boss.strikeParts, part => part.enabled), "立即关窗");
                        panel.Hit(20f);
                        Require(boss.Poise == 0f, "失衡期间不会重复触发");
                        issued = true;
                    }
                    if (!boss.IsReady) return;
                    Require(!opened && panel.target.stateManager.HP == panel.target.stateManager.MaxHP, "失衡后旧攻击未命中");
                    panel.Hit(20f);
                    Require(boss.Poise == 20f, "恢复后重新累计");
                    Write("满条后攻击被打断一次，失衡恢复后重新累计");
                    Next();
                    break;
                case 3:
                    if (index >= boss.moves.Length)
                    {
                        if (!boss.IsReady || boss.animator.IsInTransition(0)) return;
                        panel.Place(new Vector3(.25f, 0f, 2.5f), true);
                        Require(boss.TryStartMove("atk_throwstone", panel.target), "接受隔墙投石");
                        Next();
                        break;
                    }
                    var move = boss.moves[index];
                    if (!issued)
                    {
                        if (!boss.IsReady || boss.animator.IsInTransition(0)) return;
                        panel.Place(GolemTestPanel.AttackTarget(move.id));
                        Require(boss.TryStartMove(move.id, panel.target), "接受 " + move.id);
                        issued = true;
                        moved = false;
                        opened = false;
                        started = Time.time;
                        return;
                    }
                    if (!moved || !boss.IsReady) return;
                    Require(!hitbox && (!move.attack || opened), move.id + " 有效窗或投射物");
                    if (move.id == "atk_throwstone")
                        Require(panel.target.stateManager.HP < panel.target.stateManager.MaxHP, "投石实际命中");
                    Write($"{move.id} PASS 目标血量 {panel.target.stateManager.HP:F0}");
                    index++;
                    issued = false;
                    started = Time.time;
                    break;
                case 4:
                    if (!moved || !boss.IsReady || boss.animator.IsInTransition(0)) return;
                    Require(opened && panel.target.stateManager.HP == panel.target.stateManager.MaxHP,
                        "石块被墙挡住，假人无伤害");
                    Write("隔墙投石：已离手，墙后的假人血量不变");
                    panel.Place(new Vector3(.25f, 0f, 1.7f));
                    Require(boss.TryStartMove("atk_ground02"), "接受致死打断测试");
                    Next();
                    break;
                case 5:
                    if (!issued)
                    {
                        boss.animator.SetInteger("GolemDeathStyle", 1);
                        panel.Hit(boss.Actor.stateManager.HP);
                        Require(boss.IsDead && !boss.IsStaggered && !hitbox, "致死优先于失衡");
                        issued = true;
                    }
                    if (elapsed < .6f) return;
                    Require(boss.CheckState("DieAlt") && !hitbox && !boss.TryStartMove("atk_ground02"), "死亡状态与攻击清理");
                    Require(Errors.Count == 0, string.Join(" | ", Errors));
                    Write("致死优先，停留在后仰死亡状态");
                    Finish(true);
                    break;
            }
        }
        catch (Exception e)
        {
            Write(e.ToString());
            Finish(false);
        }
    }

    /// <summary>复位下一验证阶段。</summary>
    private static void Next()
    {
        step++;
        started = Time.time;
        moved = false;
        opened = false;
        issued = false;
    }

    /// <summary>记录失败条件。</summary>
    private static void Require(bool value, string description)
    {
        if (!value) throw new InvalidOperationException(description);
    }

    /// <summary>追加检查结果。</summary>
    private static void Write(string result) => File.AppendAllText(Report, result + "\n");

    /// <summary>停止 Play 模式。</summary>
    private static void Finish(bool passed)
    {
        if (passed) Write("PASS ALL");
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        EditorApplication.ExitPlaymode();
    }
}
