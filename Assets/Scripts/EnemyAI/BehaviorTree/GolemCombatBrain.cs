using System;
using System.Collections.Generic;
using BehaviorDesigner.Runtime;
using UnityEngine;
using UnityEngine.AI;

/// <summary>为石像行为树读取一轮战况，并将选中的出招和走位交给石像动作控制器。</summary>
[RequireComponent(typeof(GolemEnemyController), typeof(BehaviorTree))]
public sealed class GolemCombatBrain : MonoBehaviour
{
    /// <summary>验收场景中交给石像追踪的玩家。</summary>
    [SerializeField] private ActorManager target;

    /// <summary>玩家到石像出生点超过该距离就结束追击，单位为米。</summary>
    [SerializeField, Min(1f)] private float activityRadius = 7f;

    /// <summary>石像一次自动攻击完整收招后留给玩家的反打时间，单位为秒。</summary>
    [SerializeField, Min(0f)] private float recoverySeconds = 0.65f;

    /// <summary>普通招式结束到下次可选的间隔，单位为秒。</summary>
    [SerializeField, Min(0f)] private float attackCooldown = 5f;

    /// <summary>投石动作结束到下次可选的间隔，单位为秒。</summary>
    [SerializeField, Min(0f)] private float throwCooldown = 12f;

    /// <summary>石像每秒最多转过的角度，用于原地转身和沿路转弯。</summary>
    [SerializeField, Min(1f)] private float turnDegreesPerSecond = 135f;

    /// <summary>该石像的现有移动和战斗入口。</summary>
    private GolemEnemyController controller;

    /// <summary>运行石像外部行为树的组件。</summary>
    private BehaviorTree tree;

    /// <summary>在初次启动时记录的岗位，用于返回和检查活动范围。</summary>
    private Vector3 post;

    /// <summary>移动分支每轮复用的导航路径对象。</summary>
    private NavMeshPath path;

    /// <summary>各招上次结束的游戏时间，用于冷却和选择久未使用的招式。</summary>
    private readonly Dictionary<string, float> completedAt = new();

    /// <summary>上一次被接受的招式，用于避免在有其他候选时连续重复。</summary>
    private string lastMove;

    /// <summary>行为树已经提交一次攻击，正在等待该攻击结束或失衡恢复。</summary>
    private bool awaitingRecovery;

    /// <summary>收招停顿结束，可以再次自动出招的游戏时间。</summary>
    private float nextAttackAt;

    /// <summary>当前采样中指向玩家的水平向量。</summary>
    private Vector3 towardTarget;

    /// <summary>本轮走位请求希望面对的世界方向，零向量表示停止转身。</summary>
    private Vector3 desiredFacing;

    /// <summary>上一轮已选择原地面对玩家，继续转向时采用较小的结束角度。</summary>
    private bool turningToTarget;

    /// <summary>石像离岗位过远后会先返回，靠近岗位后才重新追击。</summary>
    private bool returning;

    /// <summary>已进入近身站位，等玩家拉开后才重新向前走。</summary>
    private bool holdingMeleeDistance;

    /// <summary>本轮动作控制器允许移动和提交招式。</summary>
    public bool CanAct { get; private set; }

    /// <summary>石像刚结束攻击，仍在留给玩家的反打时间内。</summary>
    public bool IsRecovering => awaitingRecovery || Time.time < nextAttackAt;

    /// <summary>本轮应结束追击并返回岗位。</summary>
    public bool ShouldReturn { get; private set; }

    /// <summary>当前距离已离开近身站位，可以继续接近。</summary>
    public bool ShouldApproach => !holdingMeleeDistance;

    /// <summary>本轮地面选招受墙体、高度差或导航直线限制。</summary>
    public bool AttackBlocked { get; private set; }

    /// <summary>本轮与玩家的水平距离，单位为米。</summary>
    public float Distance { get; private set; }

    /// <summary>玩家相对石像当前正面的有符号水平角。正数在右侧，负数在左侧。</summary>
    public float Bearing { get; private set; }

    /// <summary>偏离正面超过 28 度时启动原地转向，开始后转到 20 度以内才停。</summary>
    public bool ShouldTurnToTarget => Math.Abs(Bearing) > (turningToTarget ? 20f : 28f);

    /// <summary>面板显示的最近一次行动或出招结果。</summary>
    public string LastAction { get; private set; }

    /// <summary>面板显示的最近一次被动作控制器接受的招式名称。</summary>
    public string LastAttack { get; private set; }

    /// <summary>验收场景是否正由行为树控制石像。</summary>
    public bool IsAutomatic => isActiveAndEnabled && tree.enabled;

    /// <summary>初始化既有组件和导航对象，并记录出生位置。</summary>
    private void Awake()
    {
        controller = GetComponent<GolemEnemyController>();
        tree = GetComponent<BehaviorTree>();
        post = transform.position;
        path = new NavMeshPath();
    }

    /// <summary>逐帧转身。受击、攻击等动作会清除旧转向和移动，恢复后开始计算反打时间。</summary>
    private void Update()
    {
        if (!controller.IsReady)
        {
            desiredFacing = Vector3.zero;
            turningToTarget = false;
            controller.SetMove(Vector3.zero);
            return;
        }

        if (desiredFacing.sqrMagnitude > 0.0001f)
        {
            Quaternion facing = Quaternion.RotateTowards(controller.PlayerModel.transform.rotation,
                Quaternion.LookRotation(desiredFacing), turnDegreesPerSecond * Time.deltaTime);
            transform.rotation = facing;
            controller.PlayerModel.transform.rotation = facing;
        }

        if (!awaitingRecovery || controller.animator.IsInTransition(0)) return;
        awaitingRecovery = false;
        completedAt[lastMove] = Time.time;
        nextAttackAt = Time.time + recoverySeconds;
    }

    /// <summary>切换自动和手动控制。暂停选招时清除普通移动请求，当前攻击仍由动作控制器完成。</summary>
    public void SetAutomatic(bool automatic)
    {
        tree.enabled = automatic;
        if (!automatic) Hold("手动控制");
    }

    /// <summary>摆位后清除返回和出招历史，使各测试站位能从相同的选招条件开始。</summary>
    public void ResetDecisionsForPlacement()
    {
        desiredFacing = Vector3.zero;
        turningToTarget = false;
        returning = false;
        holdingMeleeDistance = false;
        completedAt.Clear();
        lastMove = null;
        awaitingRecovery = false;
        nextAttackAt = 0f;
        LastAction = "已摆位";
        LastAttack = null;
    }

    /// <summary>每轮读取动作许可、玩家位置、石像朝向和攻击路线，供各分支共用。</summary>
    public void Sample()
    {
        CanAct = controller.IsReady && !controller.animator.IsInTransition(0);
        bool validTarget = target != null && target.isActiveAndEnabled &&
            !target.actorController.IsDead && target.stateManager.HP > 0f;
        float distanceFromPost = Horizontal(transform.position - post).magnitude;
        bool outside = !validTarget || Horizontal(target.transform.position - post).magnitude > activityRadius;
        if (outside || distanceFromPost > activityRadius) returning = true;
        else if (distanceFromPost <= 0.45f) returning = false;
        ShouldReturn = returning;

        Vector3 difference = validTarget ? target.transform.position - transform.position : Vector3.zero;
        towardTarget = Horizontal(difference);
        Distance = towardTarget.magnitude;
        holdingMeleeDistance = !ShouldReturn && ShouldKeepMeleeDistance(Distance, holdingMeleeDistance);
        Bearing = Vector3.SignedAngle(Horizontal(controller.PlayerModel.transform.forward), towardTarget, Vector3.up);
        AttackBlocked = CanAct && !ShouldReturn &&
            (Mathf.Abs(difference.y) > 0.75f || !controller.Actor.battleManager.HasClearAttackPath(target.transform) ||
            !HasDirectRoute(target.transform.position));
    }

    /// <summary>进到 1.45 米内停步，已经停住时等到对方拉开至 1.65 米外才向前走。</summary>
    public static bool ShouldKeepMeleeDistance(float distance, bool holding) =>
        distance <= (holding ? 1.65f : 1.45f);

    /// <summary>检查两个位置之间的导航直线，供选招前确认脚下通路。</summary>
    private bool HasDirectRoute(Vector3 destination)
    {
        return NavMesh.SamplePosition(transform.position, out var start, 0.6f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(destination, out var end, 0.6f, NavMesh.AllAreas) &&
            !NavMesh.Raycast(start.position, end.position, out _, NavMesh.AllAreas);
    }

    /// <summary>从图上的候选里选一招。优先选久未使用的招式，同等条件下沿用节点中的顺序。</summary>
    public string ChooseAttack(string[] candidates)
    {
        if (candidates == null || IsRecovering) return null;

        string chosen = null;
        float oldest = float.PositiveInfinity;
        foreach (string id in candidates)
        {
            if (!IsInAttackRange(id, Distance, Bearing)) continue;
            float previous = completedAt.TryGetValue(id, out float time) ? time : float.NegativeInfinity;
            float cooldown = id == "atk_throwstone" ? throwCooldown : attackCooldown;
            if (Time.time < previous + cooldown) continue;
            if (chosen != null && (id == lastMove || (chosen != lastMove && previous >= oldest))) continue;
            chosen = id;
            oldest = previous;
        }
        return chosen;
    }

    /// <summary>按实测站位给每招设试玩距离和方向。距离是米，正角度是石像右侧。</summary>
    public static bool IsInAttackRange(string id, float distance, float bearing)
    {
        float angle = Math.Abs(bearing);
        // 右前方的实测跃击区留给高跃和低跃，侧后分支不会先用旋转连扫抢占这个站位。
        bool jumpLane = distance >= 1.05f && distance <= 1.55f && bearing >= 36f && bearing <= 73f;
        return id switch
        {
            "atk_back01" => distance <= 1.65f && angle >= 135f,
            "atk_L_foot" => distance <= 1.05f && bearing <= -38f && bearing > -110f,
            "atk_R_foot" => distance <= 1.05f && bearing >= 38f && bearing < 110f,
            "atk_whirlwind" => distance <= 1.75f && !jumpLane,
            "atk_front01" => distance >= 1.15f && distance <= 1.9f && angle <= 32f,
            "atk_front02" => distance >= 1.2f && distance <= 2.15f && angle <= 28f,
            "atk_front03" => distance >= 1.1f && distance <= 1.95f && angle <= 35f,
            "atk_ground" => distance <= 1.2f && angle <= 35f,
            "atk_ground02" => distance <= 1.8f && angle <= 36f,
            "atk_dash" => distance >= 2.15f && distance <= 2.9f && angle <= 24f,
            "atk_jump" or "atk_jumpZ1" => jumpLane,
            "atk_throwstone" => distance >= 3.4f && distance <= 5.5f && angle <= 35f,
            _ => false
        };
    }

    /// <summary>按石像当前朝向提交一招，接受后记录招式并等待收招。投石使用本轮玩家引用。</summary>
    public void RequestAttack(string id)
    {
        desiredFacing = Vector3.zero;
        turningToTarget = false;
        if (!controller.TryStartMove(id, id == "atk_throwstone" ? target : null))
        {
            controller.SetMove(Vector3.zero);
            LastAction = "动作入口暂时拒绝，等待下一轮";
            return;
        }

        lastMove = id;
        awaitingRecovery = true;
        LastAction = "出招";
        LastAttack = Array.Find(controller.moves, move => move.id == id).label;
    }

    /// <summary>停止普通移动和上一轮转身，显示当前等待原因。</summary>
    public void Hold(string reason)
    {
        desiredFacing = Vector3.zero;
        turningToTarget = false;
        controller.SetMove(Vector3.zero);
        LastAction = reason;
    }

    /// <summary>面对玩家时先停步，再由 Update 逐帧转动根物体和模型。</summary>
    public void TurnToTarget()
    {
        controller.SetMove(Vector3.zero);
        desiredFacing = towardTarget;
        turningToTarget = true;
        LastAction = "转向玩家";
    }

    /// <summary>沿完整导航路线靠近玩家或返回岗位。脚下路线不可达时原地等待。</summary>
    public void Move(bool toPost, bool detour)
    {
        turningToTarget = false;
        Vector3 destination = toPost ? post : target.transform.position;
        if (toPost && Horizontal(destination - transform.position).sqrMagnitude <= 0.22f * 0.22f)
        {
            Hold("已回到岗位");
            return;
        }

        if (NavMesh.SamplePosition(transform.position, out var start, 0.6f, NavMesh.AllAreas) &&
            NavMesh.SamplePosition(destination, out var end, 0.6f, NavMesh.AllAreas) &&
            NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) &&
            path.status == NavMeshPathStatus.PathComplete)
        {
            Vector3[] corners = path.corners;
            for (int i = 1; i < corners.Length; i++)
            {
                Vector3 direction = Horizontal(corners[i] - transform.position);
                if (direction.sqrMagnitude <= 0.1f * 0.1f) continue;

                // 网格与物理障碍都可阻止走路。靠近墙边时还要给石像的身体留出宽度。
                float step = Mathf.Min(direction.magnitude, 0.35f);
                if (Physics.SphereCast(transform.position + Vector3.up, 0.45f, direction.normalized, out _,
                    step, LayerMask.GetMask("Ground", "Obstacle"), QueryTriggerInteraction.Ignore)) break;
                desiredFacing = direction;
                // 朝向偏差较大时先转身，避免身体沿新路线移动时脚步仍朝着旧方向。
                float angle = Vector3.Angle(controller.PlayerModel.transform.forward, direction);
                controller.SetMove(CanWalkWhileTurning(angle) ? direction : Vector3.zero);
                LastAction = toPost ? "返回岗位" : detour ? "沿导航绕障接近" : "接近玩家";
                return;
            }
        }
        Hold("暂时没有安全路线");
    }

    /// <summary>模型与步行方向相差不超过 25 度时，可以边转身边前进。</summary>
    public static bool CanWalkWhileTurning(float angle) => angle <= 25f;

    /// <summary>移除向量的竖直分量，供距离、方位和地面移动共用。</summary>
    private static Vector3 Horizontal(Vector3 vector) => new(vector.x, 0f, vector.z);
}
