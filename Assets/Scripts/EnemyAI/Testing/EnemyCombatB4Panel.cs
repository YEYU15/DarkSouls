using UnityEngine;
using UnityEngine.AI;

/// <summary>布置一对一验收。B4 使用手动指令，B5 可以在行为树和手动控制之间切换。</summary>
public sealed class EnemyCombatB4Panel : MonoBehaviour
{
    /// <summary>B5 验收面板切换跟随视角和固定斜侧视角的快捷键。</summary>
    private const KeyCode CameraSwitchKey = KeyCode.F6;

    public ActorManager player;
    public ActorManager enemy;
    public GameObject wall;
    private Vector2 scroll;
    private string message;

#if UNITY_EDITOR
    /// <summary>只在编辑器游玩时创建的素材对比器，不修改保存的 Animator。</summary>
    private GreatswordDodgePreview dodgePreview;
    /// <summary>独立的单刀收剑对比试验，退出后恢复原控制器。</summary>
    private GreatswordRecoveryPreview recoveryPreview;
    /// <summary>手动面板与 Play 检查共用同一个收剑验收器，保留本面板的逐帧姿势更新。</summary>
    public GreatswordRecoveryPreview RecoveryPreview => recoveryPreview ??= new GreatswordRecoveryPreview(Sword, player);
    /// <summary>当前玩家的四栏装备试装对象，首次穿戴时创建。</summary>
    private YBotArmorPreview armorPreview;
    /// <summary>普通招式仍在收势时，记住玩家要求启用行为树，等临时动画退出后再启用。</summary>
    private bool enableAutomaticAfterRecovery;
#endif

    /// <summary>B5 大剑兵的行为树控制组件。B4 场景中没有此组件。</summary>
    private GreatswordCombatBrain brain;

    /// <summary>等待当前动作结束的站位请求。记录摆位后是否恢复自动控制或重置跳攻冷却。</summary>
    private (Vector3 Position, bool WallEnabled, bool ResumeAutomatic, bool ResetJumpCooldown)? pendingPlacement;

    /// <summary>B5 场景启动时注册的导航网格实例。</summary>
    private NavMeshDataInstance navigation;

    /// <summary>从验收场地生成的导航数据，退出该场景时销毁。</summary>
    private NavMeshData navigationData;

    public GreatswordEnemyController Sword => enemy.actorController as GreatswordEnemyController;
    public GolemEnemyController Golem => enemy.actorController as GolemEnemyController;

    /// <summary>按当前场景的敌人类型直接提交一个动作。</summary>
    public bool RequestMove(string id) => Sword != null
        ? Sword.TryStartMove(id, airTargetPosition: player.transform.position, comboTarget: player)
        : Golem.TryStartMove(id, player);

    /// <summary>从当前站位试玩一套起跳、指定动作和落地。</summary>
    public bool RequestAirPreview(string id) =>
        Sword != null && !pendingPlacement.HasValue && (brain == null || !brain.IsAutomatic) &&
        Sword.TryPreviewAirAction(id, player.transform.position, player);

    /// <summary>B5 场景开始时用现有地面生成导航网格，隔墙按钮通过可切换的障碍物更新可走区域。</summary>
    private void Start()
    {
        if (!enemy.TryGetComponent(out brain)) return;

        var floor = GameObject.Find("Ground").GetComponent<BoxCollider>();
        var source = new NavMeshBuildSource
        {
            shape = NavMeshBuildSourceShape.Box,
            size = floor.bounds.size,
            transform = Matrix4x4.Translate(floor.bounds.center)
        };
        var settings = NavMesh.GetSettingsByIndex(0);
        navigationData = NavMeshBuilder.BuildNavMeshData(settings, new() { source },
            new Bounds(Vector3.zero, floor.bounds.size + Vector3.up * 2f),
            floor.bounds.center, Quaternion.identity);
        navigation = NavMesh.AddNavMeshData(navigationData);

        var collider = wall.GetComponent<BoxCollider>();
        var obstacle = wall.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = collider.center;
        obstacle.size = collider.size;
        obstacle.carving = true;
    }

    /// <summary>离开 B5 场景时移除本场地注册的导航网格。</summary>
    private void OnDestroy()
    {
#if UNITY_EDITOR
        recoveryPreview?.Dispose();
        dodgePreview?.Dispose();
#endif
        if (navigation.valid) navigation.Remove();
        if (navigationData != null) Destroy(navigationData);
    }

    /// <summary>每帧读取镜头快捷键和手动单刀按键，并尝试执行等待中的站位请求。</summary>
    private void Update()
    {
        if (brain != null && Input.GetKeyDown(CameraSwitchKey)) ToggleCameraView();
#if UNITY_EDITOR
        recoveryPreview?.BeforeAnimation(false);
        recoveryPreview?.FinishManualAction();
        if (enableAutomaticAfterRecovery && recoveryPreview?.Active != true)
        {
            enableAutomaticAfterRecovery = false;
            if (pendingPlacement is { } placement)
                pendingPlacement = (placement.Position, placement.WallEnabled, true, placement.ResetJumpCooldown);
            else
                brain.SetAutomatic(true);
        }
        dodgePreview?.Tick();
#endif
        if (pendingPlacement.HasValue) TryPlacePending();
        if (!pendingPlacement.HasValue && Input.GetKeyDown(KeyCode.T) &&
            Sword != null && (brain == null || !brain.IsAutomatic))
        {
#if UNITY_EDITOR
            if (recoveryPreview?.IsOpen == true) { message = recoveryPreview.Play(); return; }
            if (enableAutomaticAfterRecovery) return;
#endif
            ShowMove("Combo_Attack_01_01", "单刀");
        }
    }

#if UNITY_EDITOR
    /// <summary>Fixed 模式的角色在物理帧动画求值前撤销手腕修正，避免 Update 覆盖新姿势。</summary>
    private void FixedUpdate() => recoveryPreview?.BeforeAnimation(true);

    /// <summary>角色动画更新后施加单刀试验的手腕握柄修正，不影响其他验收动作。</summary>
    private void LateUpdate() => recoveryPreview?.ApplyWrist();
#endif

    /// <summary>设置验收站位。B5 在不能安全摆位时保留最新一次请求，等当前动作结束再执行。</summary>
    public void Place(Vector3 playerPosition, bool wallEnabled = false, bool resetJumpCooldown = false)
    {
        if (player.actorController.IsDead || enemy.actorController.IsDead)
        {
            message = "有角色已死亡，请重开当前场景后再摆位。";
            return;
        }

        if (brain == null)
        {
            if (CanPlace()) ApplyPlacement(playerPosition, wallEnabled);
            return;
        }

        // 暂停自动选招，让已经开始的动作自然结束，摆位后再按原控制模式继续。
        bool resumeAutomatic = pendingPlacement?.ResumeAutomatic ?? brain.IsAutomatic;
        if (brain.IsAutomatic) brain.SetAutomatic(false);
        pendingPlacement = (playerPosition, wallEnabled, resumeAutomatic, resetJumpCooldown);
        message = "已收到站位请求，等待当前动作结束。";
    }

    /// <summary>双方离开处决且敌人可以行动时，才允许修改双方的位置。</summary>
    private bool CanPlace()
    {
        return !player.actorController.IsExecuting && !enemy.actorController.IsExecuting &&
            (Sword != null ? Sword.IsReadyForMove : Golem.IsReady);
    }

    /// <summary>验收器用它判断本次站位是否已由面板应用。</summary>
    internal bool IsPlacementPending => pendingPlacement.HasValue;

    /// <summary>等待中的请求在可摆位时生效。有角色死亡时取消请求，并恢复原控制模式。</summary>
    private void TryPlacePending()
    {
        var placement = pendingPlacement.Value;
        if (player.actorController.IsDead || enemy.actorController.IsDead)
        {
            message = "有角色已死亡，已取消站位请求。请重开当前场景。";
        }
        else
        {
            if (!CanPlace()) return;
            ApplyPlacement(placement.Position, placement.WallEnabled);
            if (placement.ResetJumpCooldown) brain.ResetJumpCooldownForPreview();
            message = "站位已切换。";
        }

        pendingPlacement = null;
        if (placement.ResumeAutomatic) brain.SetAutomatic(true);
    }

    /// <summary>应用站位和墙体状态，把敌人放回出生点并让玩家面向敌人。</summary>
    private void ApplyPlacement(Vector3 playerPosition, bool wallEnabled)
    {
        wall.SetActive(wallEnabled);
        Position(enemy, Vector3.zero, Quaternion.identity);
        PositionPlayer(playerPosition);
    }

    public void PositionPlayer(Vector3 position)
    {
        Vector3 direction = Vector3.ProjectOnPlane(enemy.transform.position - position, Vector3.up);
        Position(player, position, Quaternion.LookRotation(direction));
        Physics.SyncTransforms();
    }

    private static void Position(ActorManager actor, Vector3 position, Quaternion facing)
    {
        actor.actorController.ResetGameplayForInventory();
        var body = actor.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = facing;
        body.linearVelocity = Vector3.zero;
        actor.transform.SetPositionAndRotation(position, facing);
        actor.actorController.PlayerModel.transform.localRotation = Quaternion.identity;
    }

    /// <summary>切换 B5 主相机的投影和位置。恢复跟随时由 CameraController 继续更新镜头。</summary>
    private void ToggleCameraView()
    {
        var view = player.actorController.cameraController;
        var camera = Camera.main;
        view.fixedView = !view.fixedView;
        camera.orthographic = view.fixedView;
        if (!view.fixedView) return;

        // 恢复原验收相机的斜侧机位和视野。
        camera.orthographicSize = 3.3f;
        camera.transform.SetPositionAndRotation(new Vector3(5.2f, 3.8f, 5.8f),
            new Quaternion(-.08365465f, .89089334f, -.18302305f, -.4072021f));
    }

    /// <summary>显示血量、相机和站位按钮及控制模式。B5 大剑兵提供半血和镜头切换按钮。</summary>
    private void OnGUI()
    {
#if UNITY_EDITOR
        if (TryGetComponent<BossAttackAudit>(out _)) return;
#endif
        GUILayout.BeginArea(new Rect(12, 12, 295, Screen.height - 24), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        var enemyHealth = enemy.stateManager;
        GUILayout.Label($"玩家 {player.stateManager.HP:0} HP   敌人 {enemyHealth.HP:0} HP");
        if (brain != null)
        {
            if (GUILayout.Button(player.actorController.cameraController.fixedView
                ? $"切换到背后视角（{CameraSwitchKey}）"
                : $"切换到固定视角（{CameraSwitchKey}）"))
                ToggleCameraView();

            float halfHealth = enemyHealth.MaxHP * 0.5f;
            bool wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !Sword.IsDead && enemyHealth.HP > halfHealth;
            // 只改生命值，控制器在下一次更新时按原流程排队播放强化。
            if (GUILayout.Button("调到半血")) enemyHealth.HP = halfHealth;
            GUI.enabled = wasEnabled;
#if UNITY_EDITOR
            if (GUILayout.Button("Boss 攻击验收 · 假人")) BossAttackAudit.Open(this);
#endif
        }
        if (Sword != null && Sword.IsEnraging) GUILayout.Label("半血强化中 · 90% 减伤");
        else if (Sword != null && Sword.IsBuffed) GUILayout.Label("已强化 · 伤害 +25% · 反打停顿 0 秒");
        if (Sword != null) GUILayout.Label($"削韧 {Sword.PoiseDamage:0}/{Sword.PoiseLimit:0}" +
            (enemy.CanBeRipostedBy(player) ? "　已失衡 · 正面可处决" : ""));
        if (Golem != null) GUILayout.Label($"韧性 {Golem.Poise:0}/{Golem.PoiseLimit:0}" + (Golem.IsStaggered ? "  失衡" : ""));
        GUILayout.Label("WASD 移动 · Shift 短按闪避 · 左键轻击");
        GUILayout.Label("Ctrl + 右键弹反 · 右键格挡 · Q 锁定 · E 处决");
        if (GUILayout.Button("正面近身")) Place(new Vector3(.12f, 0, 1.05f));
        if (GUILayout.Button("绕到背后")) Place(new Vector3(0, 0, -1.10f));
        if (GUILayout.Button("前方远处")) Place(new Vector3(.15f, 0, 4f));
        if (brain != null && GUILayout.Button("远追击测试站位（8 米）"))
            Place(new Vector3(0f, 0f, 8f), resetJumpCooldown: true);
        if (GUILayout.Button("隔墙")) Place(new Vector3(.15f, 0, 2.5f), true);
        if (GUILayout.Button("重开当前场景"))
        {
#if UNITY_EDITOR
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path, new UnityEngine.SceneManagement.LoadSceneParameters());
#endif
        }
        if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);
#if UNITY_EDITOR
        var playerController = player.actorController;
        if (brain != null && playerController.PlayerModel.name == "ybot")
            YBotArmorPreview.Draw(playerController.animator, ref armorPreview);
        if (recoveryPreview?.IsOpen == true)
        {
            recoveryPreview.Draw(ref message);
            GUILayout.EndScrollView();
            GUILayout.EndArea();
            return;
        }
#endif
        bool automatic = pendingPlacement?.ResumeAutomatic ?? (brain != null && brain.IsAutomatic);
#if UNITY_EDITOR
        automatic |= enableAutomaticAfterRecovery;
#endif
        if (brain != null)
        {
            if (GUILayout.Button(automatic ? "切换为手动控制" : "启用大剑兵行为树"))
            {
#if UNITY_EDITOR
                if (enableAutomaticAfterRecovery)
                {
                    enableAutomaticAfterRecovery = false;
                    message = "继续手动控制。";
                }
                else if (!automatic && recoveryPreview?.Active == true)
                {
                    enableAutomaticAfterRecovery = true;
                    message = "这次动作收势后启用行为树。";
                }
                else
#endif
                if (pendingPlacement is { } placement)
                    pendingPlacement = (placement.Position, placement.WallEnabled, !automatic, placement.ResetJumpCooldown);
                else
                    brain.SetAutomatic(!automatic);
            }
            if (brain.IsAutomatic)
            {
                var facts = brain.Facts;
                GUILayout.Label(brain.LastIntent);
                GUILayout.Label($"跳攻冷却 {brain.JumpCooldownRemaining:0.0} 秒");
                if (Sword.PlannedAirMove is string planned)
                {
                    var move = System.Array.Find(Sword.moveCatalog.moves, item => item.id == planned);
                    GUILayout.Label("起跳预选 " + (move?.label ?? planned));
                }
                GUILayout.Label($"水平 {facts.HorizontalDistance:0.00} 米　高度差 {facts.HeightDifference:0.00} 米");
                GUILayout.Label($"夹角 {facts.FacingAngle:0}°　连续后撤 {facts.ConsecutiveRetreatSamples} 次");
                GUILayout.Label($"攻击连线 {(facts.HasClearAttackPath ? "通畅" : "未通过检查")}　导航直线 {(facts.HasDirectNavigationPath ? "通畅" : "未通过检查")}");
            }
        }
        if (Sword != null && !automatic && !pendingPlacement.HasValue)
        {
#if UNITY_EDITOR
            recoveryPreview ??= new GreatswordRecoveryPreview(Sword, player);
            if (recoveryPreview.Draw(ref message))
            {
                GUILayout.EndScrollView();
                GUILayout.EndArea();
                return;
            }
#endif
            GUILayout.Label("T 让大剑兵出单刀");
            GUILayout.Label("Dash 闪身 · 1.5 米 · 按敌人朝向分左右");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("向左闪身"))
                message = Sword.TryStartDash(-1)
                    ? "向左闪身" : "当前无法闪身，请等动作结束。";
            if (GUILayout.Button("向右闪身"))
                message = Sword.TryStartDash(1)
                    ? "向右闪身" : "当前无法闪身，请等动作结束。";
            GUILayout.EndHorizontal();
#if UNITY_EDITOR
            dodgePreview ??= new GreatswordDodgePreview(Sword);
            dodgePreview.Draw(ref message);
#endif
            if (GUILayout.Button("弹反测试站位")) Place(new Vector3(.25f, 0, 1.34f));
            if (GUILayout.Button("挑斩起跳测试站位")) Place(new Vector3(.10f, 0, 1.15f));
            if (GUILayout.Button("空中突进测试站位")) Place(new Vector3(.22f, 0, 2.05f));
            if (GUILayout.Button("跃劈测试站位")) Place(new Vector3(0f, 0f, 2.20f));
            if (GUILayout.Button("单刀")) ShowMove("Combo_Attack_01_01", "单刀");
            if (GUILayout.Button("两段连斩")) ShowMove("Combo_Attack_01_Two", "两段连斩");
            if (GUILayout.Button("奔袭斩")) ShowMove("Run_Attack_01", "奔袭斩");
            if (GUILayout.Button("起跳（单独测试）")) ShowJump();
            if (GUILayout.Button("落地（单独测试）")) Sword.TryLand();
            foreach (var move in Sword.moveCatalog.moves)
                if (move.kind != GreatswordMoveKind.Execution && move.kind != GreatswordMoveKind.Air &&
                    move.id != GreatswordDecisionTree.LaunchSlash && move.id != GreatswordDecisionTree.GroundBuff &&
                    GUILayout.Button(move.label))
                    ShowMove(move.id, move.label);

            GUILayout.Label("空中招式 · 一键起跳并出招");
            foreach (var move in Sword.moveCatalog.moves)
            {
                if (move.id == GreatswordDecisionTree.LaunchSlash)
                {
                    if (GUILayout.Button(move.label + " → 落地")) ShowAirPreview(move);
                }
                else if (move.kind == GreatswordMoveKind.Air)
                {
                    string label = GreatswordDecisionTree.IsLeapingDive(move.id) ? "抛物线跃劈（" + move.label + "）" : move.label;
                    if (move.id == GreatswordDecisionTree.AirUppercut) label += " → 下劈（近身）";
                    if (GUILayout.Button("起跳 + " + label)) ShowAirPreview(move);
                }
            }
        }
        else if (Golem != null)
        {
            foreach (var move in Golem.moves)
                if (move.attack && GUILayout.Button(move.label)) ShowMove(move.id, move.label);
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    /// <summary>B5 手动出招前先准备对应的验收动作，然后交给原动作控制器受理。</summary>
    private void ShowMove(string id, string label)
    {
#if UNITY_EDITOR
        if (brain != null && (id == GreatswordDecisionTree.SingleSlash ||
            System.Array.Exists(GreatswordRecoveryPreview.GroundSingles, move => move.Id == id) ||
            System.Array.Exists(GreatswordRecoveryPreview.GroundCombos, move => move.Id == id)) &&
            !PrepareManualRecovery(id))
            return;
#endif
        message = RequestMove(id) ? label : "当前无法出招 · " + label;
    }

    /// <summary>单独起跳时也使用已验收的握姿，随原流程保持到落地收势结束。</summary>
    private void ShowJump()
    {
#if UNITY_EDITOR
        if (!PrepareManualRecovery("Jump_Combat_Start_0")) return;
#endif
        Sword.TryStartJump();
    }

#if UNITY_EDITOR
    /// <summary>给普通按钮挂上与验收面板相同的动画。无法安全切换时显示原因，并保留当前动作。</summary>
    private bool PrepareManualRecovery(string id)
    {
        if (brain == null) return true;
        string error = RecoveryPreview.Prepare(id);
        if (error == null) return true;
        message = error;
        return false;
    }
#endif

    /// <summary>用验收动画发起完整的空中试玩，并反馈当前是否可以起跳。</summary>
    private void ShowAirPreview(GreatswordMove move)
    {
#if UNITY_EDITOR
        if (!PrepareManualRecovery(move.id)) return;
#endif
        message = RequestAirPreview(move.id)
            ? "试玩 · " + move.label
            : move.id == GreatswordDecisionTree.AirUppercut
                ? "当前无法使用空中上挑，请确认距离在 0.80–1.45 米且大剑兵可行动。"
                : "当前无法起跳 · " + move.label;
    }
}
