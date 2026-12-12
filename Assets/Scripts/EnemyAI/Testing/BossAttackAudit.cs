#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>在 B5 使用原玩家或配对处决目标回放招式，记录每段真实接触和伤害结果。</summary>
[DefaultExecutionOrder(31000)]
public sealed class BossAttackAudit : MonoBehaviour
{
    /// <summary>一段招式的实际窗口、伤害和反馈。</summary>
    private sealed class Segment
    {
        /// <summary>从出招请求开始计算的开窗、关窗时间。允许同一段分两次开窗。</summary>
        public readonly List<(float Open, float Close)> Windows = new();
        /// <summary>该段在各个判断分支得到的结果，重复接触只保留一次。</summary>
        public readonly HashSet<string> Reasons = new();
        /// <summary>本段第一次检测到剑身接触假人的游戏秒数，从出招请求算起；负数表示未接触。</summary>
        public float FirstContact = -1f;
        /// <summary>关窗时按可见刀身测到的首次重叠时间。仅用于判断窗口是否可能开晚或关早。</summary>
        public float ClosedContact = -1f;
        /// <summary>第一次开窗前最后一次重叠的时间，便于定位是否开晚。</summary>
        public float ContactBeforeOpen = -1f;
        /// <summary>扣血前第一次读取的生命值，无扣血时为 null。</summary>
        public float? Before;
        /// <summary>最近一次扣血后的生命值。</summary>
        public float After;
        /// <summary>伤害入口是否请求普通受击动画。</summary>
        public bool Requested;
        /// <summary>角色是否进入了真实受击状态。</summary>
        public bool Feedback;
        /// <summary>这段是否已向 Console 输出摘要。</summary>
        public bool Reported;
    }

    /// <summary>B5 同时只记录一个正在验收的招式。</summary>
    private static BossAttackAudit active;
    /// <summary>提供玩家、Boss 和站位设置的 B5 面板。</summary>
    private EnemyCombatB4Panel panel;
    /// <summary>供面板选择的招式，名称与原面板一致。</summary>
    private readonly List<GreatswordMove> moves = new();
    /// <summary>当前招式按动作段顺序记录，即使事件缺失也有该段。</summary>
    private Segment[] segments;
    /// <summary>正在验收的受击者。普通招式使用玩家，本类处决使用同型敌人。</summary>
    private ActorManager receiver;
    /// <summary>配对处决需要一个独立的同型受击者，每次运行后释放。</summary>
    private GreatswordEnemyController executionTarget;
    /// <summary>在退出验收时恢复的玩家输入组件开关。</summary>
    private bool inputWasEnabled;
    /// <summary>在退出验收时恢复的玩家输入状态。</summary>
    private bool inputWasAllowed;
    /// <summary>在退出验收时恢复的玩家最大生命值。</summary>
    private float maxHealth;
    /// <summary>在退出验收时恢复的玩家生命值。</summary>
    private float health;
    /// <summary>在退出验收时恢复的大剑兵自动选招开关。</summary>
    private bool wasAutomatic;
    /// <summary>当前选中的招式在面板列表中的下标。</summary>
    private int selection;
    /// <summary>当前招式标识，用于识别动作片段所属的段。</summary>
    private string moveId;
    /// <summary>日志中使用的招式中文名。</summary>
    private string moveLabel;
    /// <summary>当前动画所在的段，从零开始。尚未进入攻击片段时为 -1。</summary>
    private int phase = -1;
    /// <summary>当前伤害盒对应的段。未开窗时为 -1。</summary>
    private int windowPhase = -1;
    /// <summary>最近一次请求受击动画的段，用于匹配真实的动画入场回调。</summary>
    private int feedbackPhase = -1;
    /// <summary>收到播放请求的游戏时间，用于显示相对于出招的秒数。</summary>
    private float started;
    /// <summary>等待 B5 应用一次新站位的播放请求。</summary>
    private bool pending;
    /// <summary>正式出招入口已接受请求，正在采样。</summary>
    private bool running;
    /// <summary>进入逐段暂停前的时间倍率。零表示未由此工具暂停。</summary>
    private float resumeScale;
    /// <summary>允许只在段间暂停，随后在同一回放继续。</summary>
    private bool pauseBetween;
    /// <summary>启用后在场景中显示剑身胶囊和受击胶囊。</summary>
    private bool showVolumes = true;
    /// <summary>站位纵向距离输入，单位为米。</summary>
    private string distance = "2.10";
    /// <summary>站位横向偏移输入，单位为米。</summary>
    private string lateral = "0";
    /// <summary>假人离地高度输入，范围从地表到训练场空中。</summary>
    private string height = "0";
    /// <summary>用于恢复验收前的玩家重力设置。</summary>
    private bool gravityWasEnabled;
    /// <summary>当前播放目标的摆位记录。</summary>
    private Vector3 position;
    /// <summary>面板选招区域的滚动位置。</summary>
    private Vector2 scroll;
    /// <summary>面板上最近一次请求的简短状态。</summary>
    private string status = "选招后点击播放。";
    /// <summary>供后台验证判断本次播放是否已完全结束。</summary>
    internal bool Busy => pending || running;

    /// <summary>打开 B5 假人面板，重复点击复用已打开的组件。</summary>
    internal static BossAttackAudit Open(EnemyCombatB4Panel owner)
    {
        if (owner.TryGetComponent<BossAttackAudit>(out var current)) return current;
        var audit = owner.gameObject.AddComponent<BossAttackAudit>();
        audit.panel = owner;
        audit.receiver = owner.player;
        var input = owner.player.actorController.PI;
        audit.inputWasEnabled = input.enabled;
        audit.inputWasAllowed = input.inputEnabled;
        audit.maxHealth = owner.player.stateManager.MaxHP;
        audit.health = owner.player.stateManager.HP;
        audit.gravityWasEnabled = owner.player.GetComponent<Rigidbody>().useGravity;
        var brain = owner.Sword.GetComponent<GreatswordCombatBrain>();
        audit.wasAutomatic = brain.IsAutomatic;
        brain.SetAutomatic(false);
        input.enabled = false;
        audit.moves.Add(new GreatswordMove { id = "Combo_Attack_01_01", label = "单刀横扫" });
        audit.moves.Add(new GreatswordMove { id = "Combo_Attack_01_Two", label = "两段连斩" });
        audit.moves.Add(new GreatswordMove { id = "Run_Attack_01", label = "奔袭斩 1" });
        foreach (var move in owner.Sword.moveCatalog.moves)
            if (move.id != GreatswordDecisionTree.GroundBuff) audit.moves.Add(move);
        return audit;
    }

    /// <summary>提供站位、逐段暂停、重复播放和碰撞范围选项。</summary>
    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(Mathf.Max(317, Screen.width - 348), 12, 336, Screen.height - 24), GUI.skin.box);
        GUILayout.Label("Boss 攻击验收");
        GUILayout.Label(status);
        showVolumes = GUILayout.Toggle(showVolumes, "显示剑身胶囊与受击范围（打开 Gizmos）");
        if (showVolumes) GUILayout.Label("绿：判定开启   灰：判定关闭   青：假人");
        pauseBetween = GUILayout.Toggle(pauseBetween, "逐段暂停");
        GUI.enabled = !Busy;
        GUILayout.BeginHorizontal();
        GUILayout.Label("距离（米）", GUILayout.Width(80));
        distance = GUILayout.TextField(distance, 12);
        GUILayout.Label("横移（米）", GUILayout.Width(80));
        lateral = GUILayout.TextField(lateral, 12);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        GUILayout.Label("高度（米）", GUILayout.Width(80));
        height = GUILayout.TextField(height, 9);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("近身")) distance = "1.05";
        if (GUILayout.Button("中段")) distance = "2.10";
        if (GUILayout.Button("剑尖")) distance = "2.85";
        if (GUILayout.Button("范围外")) distance = "11.00";
        GUILayout.EndHorizontal();
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Max(85, Screen.height - 293)));
        for (int i = 0; i < moves.Count; i++)
            if (GUILayout.Toggle(selection == i, moves[i].label, GUI.skin.button)) selection = i;
        GUILayout.EndScrollView();
        if (GUILayout.Button("播放 / 重播"))
        {
            if (Parse(distance, out float z) && Parse(lateral, out float x) && Parse(height, out float y) &&
                y >= 0f && new Vector2(x, z).sqrMagnitude >= .01f)
                Queue(moves[selection], new Vector3(x, y, z));
            else status = "请输入有效站位。";
        }
        GUI.enabled = true;
        if (resumeScale > 0f && GUILayout.Button("继续下一段")) Resume();
        GUI.enabled = !Busy;
        if (GUILayout.Button("关闭验收")) Destroy(this);
        GUI.enabled = true;
        GUILayout.EndArea();
    }

    /// <summary>读取输入框中的有限数字，避免将无效坐标传给物理系统。</summary>
    private static bool Parse(string value, out float result) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result) && float.IsFinite(result);

    /// <summary>按招式标识排队，复用和面板相同的摆位与出招。返回目录中是否有该招。</summary>
    internal bool Queue(string id, Vector3 spot)
    {
        var move = moves.Find(item => item.id == id);
        if (move == null || Busy) return false;
        Queue(move, spot);
        return true;
    }

    /// <summary>准备新回放的预期段数，并在真正摆位后提交招式。</summary>
    private void Queue(GreatswordMove move, Vector3 spot)
    {
        moveId = move.id;
        moveLabel = move.label;
        if (moveId == GreatswordDecisionTree.AirUppercut) moveLabel += "接下劈 3";
        position = spot;
        segments = new Segment[SegmentCount(moveId)];
        for (int i = 0; i < segments.Length; i++) segments[i] = new Segment();
        phase = windowPhase = feedbackPhase = -1;
        pending = true;
        status = "等待双方就位。";
        panel.Sword.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
        panel.player.GetComponent<Rigidbody>().useGravity = spot.y <= 0f && gravityWasEnabled;
        panel.Place(spot, resetJumpCooldown: true);
    }

    /// <summary>返回动作自身的段数，独立于开窗事件是否真的执行。</summary>
    private static int SegmentCount(string id) => id switch
    {
        "Combo_Attack_01_All" or "Combo_Attack_02_All" or "Combo_Attack_03_All" or "Combo_Attack_04_All" or "Combo_Attack_Air_All" => 4,
        "Combo_Attack_01_Two" or "Tornado_Attack" or "Tornado_Attack_Air" or "Parry_Counter_Attack" or GreatswordDecisionTree.AirUppercut => 2,
        _ => 1
    };

    /// <summary>由片段和动作前摇区间定位段号，开窗遗漏时后续段仍能对应正确。</summary>
    private int SegmentAt(string clip, float time)
    {
        int Four(float second, float third, float fourth) => time < second ? 0 : time < third ? 1 : time < fourth ? 2 : 3;
        return moveId switch
        {
            "Combo_Attack_01_Two" => clip.StartsWith("Combo_Attack_01_02") ? 1 : clip.StartsWith("Combo_Attack_01_01") ? 0 : -1,
            "Combo_Attack_01_All" => clip.StartsWith(moveId) ? Four(.65f, 1.40f, 2.016f) : -1,
            "Combo_Attack_02_All" => clip.StartsWith(moveId) ? Four(.85f, 1.50f, 2.51f) : -1,
            "Combo_Attack_03_All" => clip.StartsWith(moveId) ? Four(.64f, 1.24f, 1.83f) : -1,
            "Combo_Attack_04_All" => clip.StartsWith(moveId) ? Four(.84f, 1.69f, 3.47f) : -1,
            "Combo_Attack_Air_All" => clip.StartsWith(moveId) ? Four(.58f, 1.40f, 2.24f) : -1,
            "Tornado_Attack" or "Tornado_Attack_Air" => clip.StartsWith(moveId) ? clip.Contains("_End") ? 1 : 0 : -1,
            "Parry_Counter_Attack" => clip.StartsWith(moveId) ? time < .75f ? 0 : 1 : -1,
            GreatswordDecisionTree.AirUppercut => clip.StartsWith(GreatswordDecisionTree.LeapingDiveThree) ? 1 : clip.StartsWith(moveId) ? 0 : -1,
            "Combo_Attack_01_01" => clip.StartsWith("SingleAttack") || clip.StartsWith(moveId) ? 0 : -1,
            _ => clip.StartsWith(moveId) ? 0 : -1
        };
    }

    /// <summary>提交待播招式并跟踪实际片段。已走过的段按顺序出摘要，随后可在同一连段暂停。</summary>
    private void LateUpdate()
    {
        if (pending && !panel.IsPlacementPending && panel.Sword.IsReadyForMove && !panel.Sword.IsEnraging &&
            !panel.Sword.animator.IsInTransition(0)) StartMove();
        if (running)
        {
            var animator = panel.Sword.animator;
            bool next = animator.IsInTransition(0) && animator.GetAnimatorTransitionInfo(0).normalizedTime >= .5f;
            var info = next ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            var clips = next ? animator.GetNextAnimatorClipInfo(0) : animator.GetCurrentAnimatorClipInfo(0);
            if (clips.Length > 0)
            {
                var clip = clips[0].clip;
                Advance(SegmentAt(clip.name, info.normalizedTime * clip.length));
            }

            if ((Elapsed >= .25f && panel.Sword.IsReadyForMove && !animator.IsInTransition(0)) || Elapsed > 14f)
                Finish();
        }
        if (showVolumes) DrawVolumes();
    }

    /// <summary>设置测试生命值，向原动作入口提交攻击、空中试玩或处决。</summary>
    private void StartMove()
    {
        pending = false;
        receiver = panel.player;
        receiver.stateManager.HP = receiver.stateManager.MaxHP = 1000f;
        var sword = panel.Sword;
        if (moveId.StartsWith("Execution_"))
        {
            // 配对处决由双人动画在指定时刻扣血，只接受同型大剑兵目标。
            if (!executionTarget)
            {
                var clone = Instantiate(panel.enemy.gameObject, new Vector3(0f, 0f, 40f), Quaternion.identity);
                executionTarget = clone.GetComponent<GreatswordEnemyController>();
                clone.GetComponent<GreatswordCombatBrain>().SetAutomatic(false);
                // 场景中的强化特效有运行时引用，复制角色时不让处决目标再播放一份剑弧。
                foreach (var trail in clone.GetComponentsInChildren<GreatswordFireTrail>(true)) trail.enabled = false;
                pending = true;
                return;
            }
            receiver = executionTarget.Actor;
            if (!executionTarget.IsReadyForMove) { pending = true; return; }
            var body = receiver.GetComponent<Rigidbody>();
            Vector3 face = Vector3.ProjectOnPlane(-position, Vector3.up);
            Quaternion rotation = Quaternion.LookRotation(face);
            receiver.transform.SetPositionAndRotation(position, rotation);
            body.position = position;
            body.rotation = rotation;
            body.linearVelocity = Vector3.zero;
            receiver.stateManager.HP = 1f;
            Physics.SyncTransforms();
        }
        if (moveId == "Parry_Counter_Attack") sword.ArmCounter();
        bool air = moveId == GreatswordDecisionTree.LaunchSlash ||
            Array.Exists(sword.moveCatalog.moves, move => move.id == moveId && move.kind == GreatswordMoveKind.Air);
        active = this;
        started = Time.time;
        running = true;
        bool accepted = executionTarget ? sword.TryStartMove(moveId, executionTarget) :
            air ? panel.RequestAirPreview(moveId) : panel.RequestMove(moveId);
        if (accepted)
        {
            status = $"{moveLabel} · {position.z:F2} 米 · 第 {(sword.IsBuffed ? 2 : 1)} 阶段";
            return;
        }

        status = moveId == GreatswordDecisionTree.AirUppercut ? "空中上挑要求正面近身（0.80–1.45 米）。" :
            executionTarget ? "配对处决要求无墙且目标在 0.40–2.20 米内。" : "当前状态未接受出招。";
        Debug.Log($"[Boss攻击验收] {moveLabel}｜未出招｜{status}", this);
        running = false;
        ReleaseTarget();
    }

    /// <summary>更新当前段，并在进入下一段时按播放顺序报告上一段。</summary>
    private void Advance(int next)
    {
        if (next <= phase) return;
        int previous = phase;
        phase = next;
        if (previous < 0) return;
        for (int i = 0; i < phase; i++) Report(i);
        if (pauseBetween && Time.timeScale > 0f)
        {
            resumeScale = Time.timeScale;
            Time.timeScale = 0f;
            status = $"{moveLabel} · 已暂停在第 {phase + 1} 段开头";
        }
    }

    /// <summary>返回从本次出招请求开始的游戏秒数，逐段暂停期间不累计时间。</summary>
    private float Elapsed => Time.time - started;

    /// <summary>记录动画请求与最终碰撞盒开关，拒绝的候选事件不会记作开窗。</summary>
    internal static void OpenWindow(ActorManager owner, AnimationEvent request, bool allowed, bool enabled)
    {
        var audit = active;
        if (!audit || !audit.running || owner != audit.panel.enemy) return;
        int part = audit.SegmentAt(request.animatorClipInfo.clip.name, request.time);
        if (part < 0) return;
        audit.Advance(part);
        var row = audit.segments[part];
        if (!enabled || !allowed)
        {
            if (request.intParameter is not (1 or 2) || allowed)
                row.Reasons.Add(allowed ? "武器管理器未打开碰撞盒" : "动画事件未获准开启碰撞盒");
            return;
        }

        if (!audit.panel.Sword.IsStompWindow) audit.StartWindow(part);
    }

    /// <summary>右脚真正触地时开始记录第三段的伤害窗口。</summary>
    internal static void OpenStomp(ActorManager owner)
    {
        if (active && active.running && owner == active.panel.enemy) active.StartWindow(2);
    }

    /// <summary>记录指定段的实际开启时间，同一窗口连续开启只写一次。</summary>
    private void StartWindow(int part)
    {
        if (windowPhase >= 0 && windowPhase != part) EndWindow();
        windowPhase = part;
        var boxes = segments[part].Windows;
        if (boxes.Count == 0 || boxes[^1].Close >= 0f) boxes.Add((Elapsed, -1f));
    }

    /// <summary>记录碰撞盒实际关闭的时刻，重复关闭空盒不产生窗口。</summary>
    internal static void CloseWindow(ActorManager owner)
    {
        if (active && active.running && owner == active.panel.enemy) active.EndWindow();
    }

    /// <summary>结束最后一段仍开的窗口。</summary>
    private void EndWindow()
    {
        if (windowPhase < 0) return;
        var boxes = segments[windowPhase].Windows;
        if (boxes.Count > 0 && boxes[^1].Close < 0f) boxes[^1] = (boxes[^1].Open, Elapsed);
        windowPhase = -1;
    }

    /// <summary>从物理查询记录几何接触，包括已经在本刀命中名单里的目标。</summary>
    internal static void Contact(ActorManager owner, ActorManager target, bool open, string reason = null)
    {
        var audit = active;
        if (!audit || !audit.running || owner != audit.panel.enemy || target != audit.receiver) return;
        int part = open && audit.windowPhase >= 0 ? audit.windowPhase : audit.phase;
        if (part < 0 || audit.segments[part].Reported) return;
        var row = audit.segments[part];
        if (open)
        {
            if (row.FirstContact < 0f) row.FirstContact = audit.Elapsed;
        }
        else if (row.Windows.Count == 0) row.ContactBeforeOpen = audit.Elapsed;
        else if (row.ClosedContact < 0) row.ClosedContact = audit.Elapsed;
        if (reason != null) row.Reasons.Add(reason);
    }

    /// <summary>判断是否应在关窗时额外检查这一帧的可见武器重叠，仅在验收回放期间打开。</summary>
    internal static bool ObserveClosed(ActorManager owner) =>
        active && active.running && active.phase >= 0 && owner == active.panel.enemy && !active.executionTarget &&
        !(active.moveId == "Combo_Attack_04_All" && active.phase == 2);

    /// <summary>记录实际执行的伤害拦截原因，忽略其他来源的伤害。</summary>
    internal static void Outcome(ActorManager target, WeaponController weapon, string reason)
    {
        var audit = active;
        if (!audit || !audit.running || weapon == null || weapon.weaponManager.actorManager != audit.panel.enemy ||
            target != audit.receiver) return;
        int part = audit.windowPhase >= 0 ? audit.windowPhase : audit.phase;
        if (part >= 0) audit.segments[part].Reasons.Add(reason);
    }

    /// <summary>记录同一次真实伤害结算的前后血量，以及是否请求普通受击。</summary>
    internal static void Damage(ActorManager target, WeaponController weapon, float before, float after, bool requestHit)
    {
        var audit = active;
        if (!audit || !audit.running || weapon.weaponManager.actorManager != audit.panel.enemy || target != audit.receiver) return;
        int part = audit.executionTarget ? 0 : audit.windowPhase >= 0 ? audit.windowPhase : audit.phase;
        if (part < 0) return;
        var row = audit.segments[part];
        if (after < before) { row.Before ??= before; row.After = after; }
        else row.Reasons.Add("伤害处理后 HP 未减少");
        if (!requestHit) return;
        row.Requested = true;
        audit.feedbackPhase = part;
    }

    /// <summary>由 ActorController 真正进入受击状态时调用。</summary>
    internal static void HitEntered(ActorManager target)
    {
        if (active && active.running && target == active.receiver && active.feedbackPhase >= 0)
        {
            active.segments[active.feedbackPhase].Feedback = true;
            active.feedbackPhase = -1;
        }
    }

    /// <summary>输出一段验收记录。先区分从未开窗、接触、伤害结算和受击状态入场。</summary>
    private void Report(int part)
    {
        var row = segments[part];
        if (row.Reported) return;
        row.Reported = true;
        string boxes = row.Windows.Count == 0 ? "本段未开启判定" :
            string.Join("、", row.Windows.ConvertAll(span => $"开启 {span.Open:F2}s｜关闭 {(span.Close >= 0f ? span.Close : Elapsed):F2}s"));
        string touch = row.FirstContact >= 0f ? $"已接触假人 {row.FirstContact:F2}s" : "未接触假人";
        if (row.FirstContact < 0f && row.ContactBeforeOpen >= 0f) touch += $"｜开窗前刀身重叠至 {row.ContactBeforeOpen:F2}s";
        if (row.FirstContact < 0f && row.ClosedContact >= 0f) touch += $"｜关窗后刀身重叠 {row.ClosedContact:F2}s";
        string damage = row.Before is float before ? $"HP {before:0.#}→{row.After:0.#}" : "未命中，HP 未减少";
        string feedback = row.Feedback ? "受击反馈已触发" : row.Requested ? "已请求 OnHit，未收到受击状态入场" : "未触发受击反馈";
        string source = executionTarget ? "配对处决" : panel.Sword.IsBuffed ? "剑身（火焰仅视觉）" : "剑身";
        if (moveId == "Combo_Attack_04_All" && part == 2)
            source = panel.Sword.IsBuffed ? "右脚踏地火焰" : "右脚踏地";
        if (executionTarget) { boxes = "配对处决定时结算"; touch = "双人对位"; feedback = "使用配对受击动画"; }
        string reason = row.Reasons.Count == 0 || row.Before.HasValue && row.Feedback ? "" : $"｜原因：{string.Join("、", row.Reasons)}";
        Debug.Log($"[Boss攻击验收] {moveLabel}｜第{part + 1}段｜{source}｜{boxes}｜{touch}｜{damage}｜{feedback}{reason}｜起始距离 {position.z:F2}、横移 {position.x:F2}、高度 {position.y:F2} 米", this);
    }

    /// <summary>收尾时报告最后一段和从未进入的预期段。</summary>
    private void Finish()
    {
        EndWindow();
        for (int i = 0; i < segments.Length; i++) Report(i);
        running = false;
        status = $"{moveLabel} · 验收结束，可重播";
        ReleaseTarget();
    }

    /// <summary>清除本轮处决目标并恢复面板的普通玩家目标。</summary>
    private void ReleaseTarget()
    {
        if (active == this) active = null;
        if (executionTarget) Destroy(executionTarget.gameObject);
        executionTarget = null;
        receiver = panel.player;
        receiver.GetComponent<Rigidbody>().useGravity = gravityWasEnabled;
    }

    /// <summary>恢复暂停前的速度，继续同一次连段。</summary>
    private void Resume()
    {
        if (resumeScale <= 0f) return;
        Time.timeScale = resumeScale;
        resumeScale = 0f;
        status = $"{moveLabel} · 继续";
    }

    /// <summary>关闭工具后恢复原玩家输入、生命值与大剑兵的选招开关。</summary>
    private void OnDestroy()
    {
        Resume();
        if (!panel || !panel.player) return;
        ReleaseTarget();
        var input = panel.player.actorController.PI;
        if (input)
        {
            input.enabled = inputWasEnabled;
            input.inputEnabled = inputWasAllowed;
        }
        panel.player.stateManager.MaxHP = maxHealth;
        panel.player.stateManager.HP = health;
        if (panel.Sword && panel.Sword.TryGetComponent<GreatswordCombatBrain>(out var brain)) brain.SetAutomatic(wasAutomatic);
    }

    /// <summary>绘制用于命中检测的大剑胶囊与目标受击胶囊。</summary>
    private void DrawVolumes()
    {
        var sweep = panel.Sword.GetComponentInChildren<GreatswordBladeSweep>();
        if (sweep && sweep.StompWindow)
        {
            if (sweep.StompLanded)
            {
                var hit = sweep.StompGround;
                Quaternion ground = Quaternion.FromToRotation(Vector3.up, hit.normal);
                Vector3 height = hit.normal * GreatswordBladeSweep.StompHeight;
                Vector3 radial = ground * Vector3.right * sweep.StompRadius;
                Quaternion step = Quaternion.AngleAxis(360f / 32f, hit.normal);
                for (int i = 0; i < 32; i++)
                {
                    Vector3 a = hit.point + radial;
                    radial = step * radial;
                    Vector3 b = hit.point + radial;
                    Debug.DrawLine(a, b, Color.green);
                    Debug.DrawLine(a + height, b + height, Color.green);
                    if (i % 8 == 0) Debug.DrawLine(a, a + height, Color.green);
                }
            }
        }
        else if (sweep && sweep.Window)
        {
            Pose root = sweep.ReadCapsule(out float length);
            Vector3 up = root.rotation * Vector3.up;
            DrawCapsule(root.position - up * (length * .5f), up, root.rotation * Vector3.right,
                root.rotation * Vector3.forward, GreatswordBladeSweep.BladeRadius, length * .5f,
                sweep.Window.enabled ? Color.green : Color.gray);
        }
        if (!receiver || !receiver.battleManager.TryGetComponent<CapsuleCollider>(out var capsule)) return;
        var pose = capsule.transform;
        Vector3 c = pose.TransformPoint(capsule.center);
        float radius = capsule.radius * Mathf.Max(Mathf.Abs(pose.lossyScale.x), Mathf.Abs(pose.lossyScale.z));
        float halfHeight = Mathf.Max(0f, capsule.height * Mathf.Abs(pose.lossyScale.y) * .5f - radius);
        DrawCapsule(c, pose.up, pose.right, pose.forward, radius, halfHeight, Color.cyan);
    }

    /// <summary>在 Game 或 Scene 的 Gizmos 中画出胶囊中段和两端半球轮廓。</summary>
    private static void DrawCapsule(Vector3 center, Vector3 up, Vector3 right, Vector3 forward, float radius, float height, Color color)
    {
        Vector3 a = center - up * height, b = center + up * height;
        const int steps = 20;
        for (int i = 0; i < steps; i++)
        {
            float angle = i * 2f * Mathf.PI / steps, next = (i + 1) * 2f * Mathf.PI / steps;
            Vector3 x = radius * (Mathf.Cos(angle) * right + Mathf.Sin(angle) * forward);
            Vector3 y = radius * (Mathf.Cos(next) * right + Mathf.Sin(next) * forward);
            Debug.DrawLine(a + x, a + y, color, 0f, false);
            Debug.DrawLine(b + x, b + y, color, 0f, false);
            if (i % 5 == 0) Debug.DrawLine(a + x, b + x, color, 0f, false);
        }
        for (int axis = 0; axis < 2; axis++)
        {
            Vector3 side = axis == 0 ? right : forward;
            for (int i = 0; i < steps / 2; i++)
            {
                float angle = i * 2f * Mathf.PI / steps, next = (i + 1) * 2f * Mathf.PI / steps;
                Vector3 x = radius * (Mathf.Cos(angle) * side + Mathf.Sin(angle) * up);
                Vector3 y = radius * (Mathf.Cos(next) * side + Mathf.Sin(next) * up);
                Debug.DrawLine(b + x, b + y, color, 0f, false);
                Debug.DrawLine(a - x, a - y, color, 0f, false);
            }
        }
    }
}
#endif
