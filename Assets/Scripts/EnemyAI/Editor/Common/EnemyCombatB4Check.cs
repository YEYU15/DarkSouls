using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

[InitializeOnLoad]
public static class EnemyCombatB4Check
{
    private const string Key = "EnemyCombatB4Check";
    private static readonly List<string> Errors = new();
    private static IEnumerator steps;
    private static float until;
    private static bool golem;
    private static string Report => "Evidence/B4/" + (SessionState.GetBool(Key + "Golem", false) ? "golem" : "sword") + ".txt";

    static EnemyCombatB4Check() => EditorApplication.playModeStateChanged += ModeChanged;
    public static void Sword() => Begin(false, EnemyCombatB4Build.SwordScene);
    public static void Golem() => Begin(true, EnemyCombatB4Build.GolemScene);

    private static void Begin(bool boss, string scene)
    {
        SessionState.SetBool(Key + "Golem", boss);
        SessionState.SetBool(Key, true);
        File.WriteAllText(Report, "");
        EditorSceneManager.OpenScene(scene);
        EditorApplication.EnterPlaymode();
    }

    private static void ModeChanged(PlayModeStateChange state)
    {
        if (!SessionState.GetBool(Key, false)) return;
        if (state == PlayModeStateChange.EnteredEditMode)
        {
            SessionState.EraseBool(Key);
            EditorApplication.Exit(File.ReadAllText(Report).Contains("PASS ALL") ? 0 : 1);
        }
        if (state != PlayModeStateChange.EnteredPlayMode) return;
        golem = SessionState.GetBool(Key + "Golem", false);
        Errors.Clear();
        until = Time.time;
        steps = golem ? TestGolem() : TestSword();
        Application.logMessageReceived += Log;
        EditorApplication.update += Tick;
    }

    private static void Tick()
    {
        if (Time.time < until) return;
        try
        {
            if (Errors.Count != 0) throw new InvalidOperationException(string.Join("\n", Errors));
            if (steps.MoveNext())
            {
                until = Time.time + (steps.Current is float delay ? delay : 0f);
                return;
            }
            Write("PASS ALL");
        }
        catch (Exception e) { Write(e.ToString()); }
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= Log;
        EditorApplication.ExitPlaymode();
    }

    private static void Log(string message, string stack, LogType type)
    {
        if (stack.Contains("UnityEditor.Search.SearchDatabase")) return;
        bool invalidAnimator = message.Contains("has no receiver") ||
            (message.StartsWith("Parameter '", StringComparison.Ordinal) && message.Contains("does not exist"));
        if ((type is LogType.Error or LogType.Exception or LogType.Assert || invalidAnimator) && !Errors.Contains(message))
            Errors.Add(message);
    }

    private static IEnumerator TestSword()
    {
        yield return .4f;
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var player = panel.player;
        var input = (InputManager)player.actorController.PI;
        var sword = panel.Sword;
        Require(PlayerReady(player) && sword.IsReadyForMove && sword.animator.GetBool("IsGround"), "双方已接地可行动");

        var start = player.transform.position;
        input.DirectionVector = Vector3.right;
        input.DirectionMagnitude = 1f;
        for (float stop = Time.time + .3f; Time.time < stop;)
        {
            input.DirectionVector = Vector3.right;
            input.DirectionMagnitude = 1f;
            yield return null;
        }
        Require(Vector3.Distance(start, player.transform.position) > .35f, "玩家移动");
        panel.Place(new Vector3(.35f, 0, 1.65f));
        yield return .12f;
        input.lockOn = true;
        yield return .08f;
        Require(player.actorController.cameraController.LockState, "真实锁定入口");
        player.actorController.cameraController.LockOff();
        Write("玩家方向输入驱动移动，锁定选中大剑兵");

        float hp = player.stateManager.HP;
        Require(panel.RequestMove("Combo_Attack_01_01"), "大剑兵单刀基准");
        yield return 2.45f;
        Require(player.stateManager.HP == hp - 20f, "单刀实际命中玩家");
        Write("同站位单刀基准扣 20 HP");

        panel.Place(new Vector3(.35f, 0, 1.65f));
        yield return .14f;
        hp = player.stateManager.HP;
        Require(panel.RequestMove("Combo_Attack_01_01"), "闪避对照单刀");
        yield return .16f;
        typeof(PlayerInputInterface).GetProperty("DodgeDirection",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(input, Vector3.left);
        input.roll = true;
        bool rolled = false, invulnerable = false;
        for (float stop = Time.time + .95f; Time.time < stop;)
        {
            rolled |= player.actorController.CheckState("Roll");
            invulnerable |= player.stateManager.IsInvincible;
            yield return null;
        }
        Require(rolled && invulnerable && player.stateManager.HP == hp, "翻滚状态、无敌帧和避开同站位单刀");
        Write("玩家翻滚进入无敌帧，并避开同站位单刀");

        for (float stop = Time.time + 2f; Time.time < stop && (!PlayerReady(player) || !sword.IsReadyForMove);)
            yield return null;
        panel.Place(new Vector3(.10f, 0, 1.15f));
        yield return .14f;
        hp = player.stateManager.HP;
        Require(panel.RequestMove("Attack_Up_Floor_To_Air"), "提交挑斩起跳");
        for (float stop = Time.time + 5f; Time.time < stop && !sword.CheckState("GreatswordAirReady");)
            yield return null;
        Require(sword.CheckState("GreatswordAirReady"), "挑斩后进入空中等待");
        Write($"挑斩起跳（站位 0.10, 1.15）实际伤害 {hp - player.stateManager.HP:F0} HP");
        Require(sword.TryLand(), "挑斩后落地");
        for (float stop = Time.time + 4f; Time.time < stop && (!PlayerReady(player) || !sword.IsReadyForMove);)
            yield return null;

        foreach (var position in new[] { new Vector3(.22f, 0, 2.05f), new Vector3(.7f, 0, 2.75f),
                     new Vector3(1.1f, 0, 1.8f), new Vector3(.45f, .9f, 2.45f),
                     new Vector3(.35f, 1.9f, 2f) })
        {
            panel.Place(new Vector3(position.x, 0, position.z));
            yield return .14f;
            hp = player.stateManager.HP;
            Require(sword.TryStartJump(), "空中突进前起跳");
            for (float stop = Time.time + 5f; Time.time < stop &&
                (!sword.CheckState("GreatswordAirReady") || sword.animator.IsInTransition(0));)
                yield return null;
            var playerBody = player.GetComponent<Rigidbody>();
            if (position.y > 0)
            {
                // 测试固定高度的碰撞范围，玩家实际起跳由正常输入另行验证。
                playerBody.constraints = RigidbodyConstraints.FreezeAll;
                panel.PositionPlayer(position);
            }
            Require(panel.RequestMove("Dash_Air_Attack"), "提交空中突进");
            var blade = sword.Actor.weaponManager.WeaponHandleRight.GetComponentInChildren<Collider>();
            bool opened = false;
            string bladeAtClosest = "";
            float closest = float.PositiveInfinity;
            for (float stop = Time.time + .65f; Time.time < stop;)
            {
                if (blade.enabled)
                {
                    opened = true;
                    var chest = player.transform.position + Vector3.up;
                    float distance = Vector3.Distance(blade.ClosestPoint(chest), chest);
                    if (distance < closest)
                    {
                        closest = distance;
                        bladeAtClosest = blade.bounds.center.ToString("F2");
                    }
                }
                yield return null;
            }
            playerBody.constraints = RigidbodyConstraints.FreezeRotation;
            yield return .35f;
            for (float stop = Time.time + 5f; Time.time < stop && (!PlayerReady(player) || !sword.IsReadyForMove);)
                yield return null;
            Require(sword.IsReadyForMove && opened, "空中突进开窗并落地");
            Write($"空中突进 {position} 实际伤害 {hp - player.stateManager.HP:F0} HP，刀身中心 {bladeAtClosest}，距玩家胸部 {closest:F2} 米");
        }

        panel.Place(new Vector3(0, 0, -1.1f));
        yield return .15f;
        Require(!player.directorManager.CanExecute(panel.enemy, out bool back) && !back, "大剑兵拒绝背刺");
        Require(player.interactionManager.FindHighestPriorityEvent() == null, "背后不提供处决交互");
        float enemyHP = panel.enemy.stateManager.HP;
        input.InteractRequest = true;
        yield return .2f;
        Require(!sword.IsExecuting && !player.actorController.IsExecuting && panel.enemy.stateManager.HP == enemyHP,
            "背后按交互不会锁定双方或扣除 Boss 血量");
        Write("大剑兵免疫背刺");

        panel.Place(new Vector3(.25f, 0, 1.34f));
        yield return .16f;
        Require(!player.directorManager.CanExecute(panel.enemy, out _), "正面处决需要先弹反");
        hp = player.stateManager.HP;
        Require(panel.RequestMove("Combo_Attack_01_01"), "弹反用单刀");
        yield return .06f;
        input.LT = true;
        bool counter = false;
        float parryOpened = -1f, parryClosed = -1f, damageAt = -1f;
        float attackStarted = Time.time - .06f;
        for (float stop = Time.time + 1.4f; Time.time < stop && !panel.enemy.CanBeRipostedBy(player);)
        {
            if (player.stateManager.IsCounterBackEnable && parryOpened < 0) parryOpened = Time.time - attackStarted;
            if (!player.stateManager.IsCounterBackEnable && parryOpened >= 0 && parryClosed < 0) parryClosed = Time.time - attackStarted;
            if (player.stateManager.HP < hp && damageAt < 0) damageAt = Time.time - attackStarted;
            counter |= player.stateManager.IsCounterBackEnable;
            yield return null;
        }
        Require(counter && panel.enemy.CanBeRipostedBy(player) && player.stateManager.HP == hp,
            $"实际武器碰撞弹反，窗口 {parryOpened:F3}–{parryClosed:F3}，命中 {damageAt:F3}，玩家 HP {player.stateManager.HP}");
        Write("玩家弹反窗口接住实际武器碰撞，剑兵进入硬直");
        for (float stop = Time.time + 1.5f; Time.time < stop && !player.directorManager.CanExecute(panel.enemy, out _);)
            yield return null;
        Require(player.directorManager.CanExecute(panel.enemy, out back) && !back, "弹反者取得正面处决");
        Require(player.interactionManager.FindHighestPriorityEvent() != null, "正面处决来自实际场景交互触发器");
        panel.enemy.stateManager.HP = 35f;
        input.InteractRequest = true;
        yield return .2f;
        Require(sword.IsExecuting, "正面处决开始");
        for (float stop = Time.time + 7f; Time.time < stop &&
            (!sword.IsDead || !sword.CheckState("RiposteDeath") || !PlayerReady(player));)
            yield return null;
        Require(panel.enemy.stateManager.HP == 0f && sword.IsDead && sword.CheckState("RiposteDeath") &&
            PlayerReady(player), "正面处决致死，播放配对死亡并恢复玩家");
        Write("正面处决一次伤害，剑兵进入配对死亡，玩家恢复输入");
    }

    private static IEnumerator TestGolem()
    {
        yield return .4f;
        var panel = Object.FindAnyObjectByType<EnemyCombatB4Panel>();
        var player = panel.player;
        var input = (InputManager)player.actorController.PI;
        var boss = panel.Golem;
        panel.Place(new Vector3(.2f, 0, .91f));
        yield return .14f;
        Require(panel.RequestMove("atk_ground02"), "提交双手砸地");
        input.RB = true;
        yield return .75f;
        Require(boss.Poise == 20f && !boss.IsStaggered && boss.IsInAttackState(), "真实玩家轻击扣血，未满继续出招");
        Write("玩家剑刃实际命中，韧性 20/60，双手砸地继续");
        for (float stop = Time.time + 7f; Time.time < stop && (!PlayerReady(player) || !boss.IsReady);)
            yield return null;
        for (int i = 0; i < 2; i++)
        {
            Require(PlayerReady(player) && boss.IsReady, "双方能再次行动");
            panel.Place(new Vector3(.2f, 0, .91f));
            yield return .13f;
            input.RB = true;
            yield return .9f;
            Require(boss.Poise == 40f + i * 20f && !boss.IsStaggered, "待机时韧性累积");
            for (float stop = Time.time + 2f; Time.time < stop && !PlayerReady(player);)
                yield return null;
        }
        panel.Place(new Vector3(.2f, 0, .91f));
        yield return .14f;
        Require(panel.RequestMove("atk_ground02"), "满条后再次提交砸地");
        input.RB = true;
        yield return .75f;
        Require(boss.Poise == 0f && boss.IsStaggered && Array.TrueForAll(boss.strikeParts, part => !part.enabled),
            "真实玩家轻击使满韧性攻击打断一次");
        Write("待机满条保持。下一次攻击中被实际轻击打断，碰撞窗关闭并清零");
        for (float stop = Time.time + 6f; Time.time < stop && !boss.IsReady;)
            yield return null;
        Require(boss.IsReady, "失衡后恢复");
        panel.Place(new Vector3(.2f, 0, .91f));
        yield return .14f;
        input.RB = true;
        yield return .9f;
        Require(boss.Poise == 20f && !boss.IsStaggered, "失衡后重新从零累计");
        Write("失衡恢复后，玩家下一次轻击将韧性从 0 累积到 20");
        for (float stop = Time.time + 2f; Time.time < stop && !PlayerReady(player);)
            yield return null;

        foreach (var id in new[] { "atk_L_foot", "atk_jump", "atk_throwstone" })
        {
            panel.Place(GolemTestPanel.AttackTarget(id));
            yield return .14f;
            float before = player.stateManager.HP;
            Require(panel.RequestMove(id), "接受 " + id);
            yield return .35f;
            for (float stop = Time.time + 10f; Time.time < stop && (!PlayerReady(player) || !boss.IsReady);)
                yield return null;
            Require(boss.IsReady && player.stateManager.HP < before, $"{id} 实际命中玩家，HP {before}->{player.stateManager.HP}");
            Write($"{id} 实际命中玩家，扣 {before - player.stateManager.HP:F0} HP");
        }
        panel.Place(GolemTestPanel.AttackTarget("atk_throwstone"));
        yield return .14f;
        float hp = player.stateManager.HP;
        Require(panel.RequestMove("atk_throwstone"), "投石闪避对照");
        for (float stop = Time.time + 9f; Time.time < stop && Object.FindAnyObjectByType<GolemStone>() == null;)
            yield return null;
        Require(Object.FindAnyObjectByType<GolemStone>() != null, "石块已离手");
        typeof(PlayerInputInterface).GetProperty("DodgeDirection",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).SetValue(input, Vector3.left);
        input.roll = true;
        bool rolled = false;
        for (float stop = Time.time + 2f; Time.time < stop;)
        {
            rolled |= player.actorController.CheckState("Roll");
            yield return null;
        }
        Require(rolled && player.stateManager.HP == hp, "同站位投石已离手，玩家翻滚避开");
        for (float stop = Time.time + 6f; Time.time < stop && !boss.IsReady;)
            yield return null;
        Write("同站位等石块离手后向侧面翻滚，玩家血量不变");

        panel.Place(new Vector3(.15f, 0, 2.5f), true);
        yield return .14f;
        Require(panel.wall.activeSelf && !panel.enemy.battleManager.HasClearAttackPath(panel.player.transform),
            "隔墙站位阻断攻击路径");
        hp = player.stateManager.HP;
        Require(panel.RequestMove("atk_throwstone"), "提交隔墙投石");
        yield return .35f;
        for (float stop = Time.time + 10f; Time.time < stop && !boss.IsReady;)
            yield return null;
        Require(player.stateManager.HP == hp, $"隔墙投石未扣血，血量 {hp}->{player.stateManager.HP}，位置 {player.transform.position}");
        Write("隔墙投石挡住，玩家血量不变");
    }

    private static bool PlayerReady(ActorManager actor) => actor.actorController.CanProcessActions() &&
        actor.actorController.IsInGroundState() && !actor.actorController.animator.IsInTransition(0);
    private static void Write(string line) => File.AppendAllText(Report, line + "\n");
    private static void Require(bool result, string detail) { if (!result) throw new InvalidOperationException(detail); }
}
