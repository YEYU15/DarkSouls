using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>在石像实战验收场景切换控制模式、摆位、显示战况和手动提交招式。</summary>
public sealed class GolemB5Panel : MonoBehaviour
{
    /// <summary>用玩家输入操作的角色。</summary>
    [SerializeField] private ActorManager player;

    /// <summary>场景中的石像动作控制器。</summary>
    [SerializeField] private GolemEnemyController golem;

    /// <summary>运行石像行为树的战况组件。</summary>
    [SerializeField] private GolemCombatBrain brain;

    /// <summary>用来布置隔墙战况的实体墙。</summary>
    [SerializeField] private BoxCollider wall;

    /// <summary>场地的可行走地面。</summary>
    [SerializeField] private BoxCollider floor;

    /// <summary>开阔场地的导航数据。</summary>
    private NavMeshData openNavigation;

    /// <summary>第一次使用墙体时生成的隔墙导航数据。</summary>
    private NavMeshData wallNavigation;

    /// <summary>当前注册的导航网格实例。</summary>
    private NavMeshDataInstance navigation;

    /// <summary>当前等待执行的摆位，以及执行后要恢复的控制模式。</summary>
    private (Vector3 Position, bool WallEnabled, bool ResumeAutomatic)? pendingPlacement;

    /// <summary>左侧面板的滚动位置。</summary>
    private Vector2 scroll;

    /// <summary>向玩家显示摆位和手动动作请求的结果。</summary>
    private string message;

    /// <summary>场景开始时注册开阔场地的导航数据。</summary>
    private void Start()
    {
        openNavigation = BuildNavigation(false);
        navigation = NavMesh.AddNavMeshData(openNavigation);
    }

    /// <summary>退出场景时注销导航网格并销毁运行时生成的数据。</summary>
    private void OnDestroy()
    {
        if (navigation.valid) navigation.Remove();
        if (openNavigation != null) Destroy(openNavigation);
        if (wallNavigation != null) Destroy(wallNavigation);
    }

    /// <summary>等待双方动作结束后再摆位，并在这一步恢复原控制模式。</summary>
    private void Update()
    {
        if (pendingPlacement is not { } placement) return;
        if (CharactersAlive())
        {
            if (!golem.IsReady || golem.animator.IsInTransition(0) ||
                !player.actorController.CanProcessActions() || !player.actorController.IsInGroundState()) return;
            ApplyPlacement(placement.Position, placement.WallEnabled);
            message = "站位已切换";
        }
        else
        {
            message = "有角色已死亡，请重开场景";
        }
        pendingPlacement = null;
        if (placement.ResumeAutomatic) brain.SetAutomatic(true);
    }

    /// <summary>检查双方是否能继续验收，死亡角色需要重开场景。</summary>
    private bool CharactersAlive() => !player.actorController.IsDead && !golem.IsDead &&
        player.stateManager.HP > 0f && golem.Actor.stateManager.HP > 0f;

    /// <summary>接收站位按钮的请求，暂停自动选招以便当前动作自然结束。</summary>
    private void QueuePlacement(Vector3 position, bool wallEnabled = false)
    {
        if (!CharactersAlive())
        {
            message = "有角色已死亡，请重开场景";
            return;
        }
        bool resume = pendingPlacement?.ResumeAutomatic ?? brain.IsAutomatic;
        brain.SetAutomatic(false);
        pendingPlacement = (position, wallEnabled, resume);
        message = "已收到站位请求，等待双方动作结束";
    }

    /// <summary>将双方移到指定站位，且让墙体和对应导航网格在同一帧生效。</summary>
    private void ApplyPlacement(Vector3 playerPosition, bool wallEnabled)
    {
        if (wall.gameObject.activeSelf != wallEnabled)
        {
            if (wallEnabled && wallNavigation == null) wallNavigation = BuildNavigation(true);
            navigation.Remove();
            wall.gameObject.SetActive(wallEnabled);
            navigation = NavMesh.AddNavMeshData(wallEnabled ? wallNavigation : openNavigation);
        }
        PlaceActor(golem, Vector3.zero, Quaternion.identity);
        PlaceActor(player.actorController, playerPosition, Quaternion.LookRotation(-playerPosition));
        Physics.SyncTransforms();
        brain.ResetDecisionsForPlacement();
    }

    /// <summary>复用角色的速度清理入口，再把刚体、根物体和模型放到验收朝向。</summary>
    private static void PlaceActor(ActorController actor, Vector3 position, Quaternion facing)
    {
        actor.ResetGameplayForInventory();
        var body = actor.GetComponent<Rigidbody>();
        body.position = position;
        body.rotation = facing;
        body.linearVelocity = Vector3.zero;
        actor.transform.SetPositionAndRotation(position, facing);
        actor.PlayerModel.transform.rotation = facing;
    }

    /// <summary>按场地和墙体的几何形状烘焙导航网格，为石像的身体宽度留出余量。</summary>
    private NavMeshData BuildNavigation(bool withWall)
    {
        var settings = NavMesh.GetSettingsByIndex(0);
        settings.agentRadius = 0.57f;
        settings.agentHeight = 2.3f;
        var sources = new List<NavMeshBuildSource> { BoxSource(floor) };
        if (withWall) sources.Add(BoxSource(wall));
        return NavMeshBuilder.BuildNavMeshData(settings, sources,
            new Bounds(Vector3.zero, floor.bounds.size + Vector3.up * 5f), floor.bounds.center, Quaternion.identity);
    }

    /// <summary>将验收场景的盒形碰撞体转换成导航几何，墙关闭时也能读取尺寸和位置。</summary>
    private static NavMeshBuildSource BoxSource(BoxCollider box) => new()
    {
        shape = NavMeshBuildSourceShape.Box,
        size = Vector3.Scale(box.size, box.transform.lossyScale),
        transform = Matrix4x4.TRS(box.transform.TransformPoint(box.center), box.transform.rotation, Vector3.one)
    };

    /// <summary>显示自动状态、韧性和摆位按钮。在手动模式下显示所有原有招式和演示。</summary>
    private void OnGUI()
    {
        GUILayout.BeginArea(new Rect(12, 12, 295, Screen.height - 24), GUI.skin.box);
        scroll = GUILayout.BeginScrollView(scroll);
        GUILayout.Label($"玩家 {player.stateManager.HP:0} HP　石像 {golem.Actor.stateManager.HP:0} HP");
        GUILayout.Label($"韧性 {golem.Poise:0}/{golem.PoiseLimit:0}" + (golem.IsStaggered ? "　失衡" : ""));
        GUILayout.Label("WASD 移动 · 左键轻击 · Shift 短按闪避");
        bool automatic = pendingPlacement?.ResumeAutomatic ?? brain.IsAutomatic;
        if (GUILayout.Button(automatic ? "切换为手动控制" : "启用石像行为树"))
        {
            if (pendingPlacement is { } placement)
                pendingPlacement = (placement.Position, placement.WallEnabled, !automatic);
            else
                brain.SetAutomatic(!automatic);
        }
        if (brain.IsAutomatic)
        {
            GUILayout.Label(brain.LastAction);
            if (!string.IsNullOrEmpty(brain.LastAttack)) GUILayout.Label("上一招　" + brain.LastAttack);
            GUILayout.Label($"距离 {brain.Distance:0.00} 米　方位 {brain.Bearing:+0;-0;0}°");
            GUILayout.Label(brain.AttackBlocked ? "出招路线受限" : "出招路线未受限");
        }
        if (!string.IsNullOrEmpty(message)) GUILayout.Label(message);
        if (GUILayout.Button("正面近身")) QueuePlacement(new Vector3(0.2f, 0f, 0.91f));
        if (GUILayout.Button("正面拳击距离")) QueuePlacement(GolemTestPanel.AttackTarget("atk_front01"));
        if (GUILayout.Button("石像左侧")) QueuePlacement(GolemTestPanel.AttackTarget("atk_L_foot"));
        if (GUILayout.Button("石像右侧")) QueuePlacement(GolemTestPanel.AttackTarget("atk_R_foot"));
        if (GUILayout.Button("石像背后")) QueuePlacement(GolemTestPanel.AttackTarget("atk_back01"));
        if (GUILayout.Button("冲撞距离")) QueuePlacement(GolemTestPanel.AttackTarget("atk_dash"));
        if (GUILayout.Button("跃击站位")) QueuePlacement(GolemTestPanel.AttackTarget("atk_jump"));
        if (GUILayout.Button("前方远处")) QueuePlacement(GolemTestPanel.AttackTarget("atk_throwstone"));
        if (GUILayout.Button("隔墙")) QueuePlacement(new Vector3(0.15f, 0f, 4f), true);
        if (GUILayout.Button("重开当前场景"))
        {
#if UNITY_EDITOR
            var scene = gameObject.scene;
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(scene.path,
                new UnityEngine.SceneManagement.LoadSceneParameters());
#endif
        }
        if (!automatic && !pendingPlacement.HasValue)
        {
            foreach (var move in golem.moves)
                if (GUILayout.Button(move.label))
                    message = golem.TryStartMove(move.id, player) ? "已提交 " + move.label : "当前无法执行 " + move.label;
        }
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }
}
