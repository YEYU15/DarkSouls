using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>按 W16 可见刀刃的实际姿势检查开窗内经过的空间，并通过原战斗入口结算命中。</summary>
[DefaultExecutionOrder(3000)]
public sealed class GreatswordBladeSweep : MonoBehaviour
{
    /// <summary>动画事件控制的武器盒，提供开关和已按 W16 网格校准的尺寸。</summary>
    private BoxCollider window;
    /// <summary>本组件接管的武器盒。</summary>
    internal Collider Window => window;
    /// <summary>网格局部坐标中的刀尖和护手前端之间的中点。</summary>
    private Vector3 bladeCenter;
    /// <summary>所有 W16 挥剑动作共用的胶囊半径，单位为世界米。</summary>
    internal const float BladeRadius = .20f;
    /// <summary>上一采样靠护手一端的球心位置及刀身朝向。</summary>
    private Pose previous;
    /// <summary>当前一刀已采到起始姿势后才允许向前一帧插值。</summary>
    private bool hasPrevious;
    /// <summary>上一物理步是否已经在动画和手腕修正后取过样。</summary>
    private bool sampledInRender;
    /// <summary>实际挥剑者，用来排除自身和已经结算的目标。</summary>
    private GreatswordEnemyController owner;
    /// <summary>仅查询身体受击传感器。</summary>
    private int sensorMask;
    /// <summary>重复使用接触结果，拥挤时扩容并重新查询。</summary>
    private Collider[] contacts = new Collider[8];
    /// <summary>四连斩四的第三段开窗后改用右脚接地点。</summary>
    internal bool StompWindow { get; set; }
    /// <summary>右脚趾骨的实时位置用于确定踏地落点。</summary>
    private Transform rightToes;
    /// <summary>脚掌首次接地后固定的世界落点和法线。</summary>
    internal RaycastHit StompGround { get; private set; }
    /// <summary>本次落脚时间，负值表示还没踩中地面。</summary>
    private float landedAt;
    /// <summary>踏地接地后才开始检测，取消或关闭窗口立即停止。</summary>
    internal bool StompLanded => StompWindow && landedAt >= 0f;
    /// <summary>一阶段只在脚旁判定；二阶段的贴地火焰从脚旁向外扩张。</summary>
    internal float StompRadius => owner.IsBuffed ? Mathf.Lerp(.45f, 1.5f, Mathf.SmoothStep(0f, 1f, (Time.time - landedAt) / .20f)) : .45f;
    /// <summary>足以覆盖脚踝和小腿的地表判定高度。</summary>
    internal const float StompHeight = .65f;
    /// <summary>脚掌只在可行走地面触发踏地。</summary>
    private int groundMask;

    /// <summary>从安装好的刀身读取真实刃段，和装配 W16 攻击盒时使用相同的网格范围。</summary>
    private void Awake()
    {
        window = GetComponentInParent<BoxCollider>();
        owner = GetComponentInParent<GreatswordEnemyController>();
        sensorMask = LayerMask.GetMask("Sensor");
        groundMask = LayerMask.GetMask("Ground");
        var bounds = GetComponent<MeshFilter>().sharedMesh.bounds;
        bladeCenter = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, .695f * .5f), bounds.center.z);
    }

    /// <summary>新刀或重开已关闭窗口时丢弃旧轨迹。同一刀连续开窗时保留上次剑位。</summary>
    internal void BeginWindow(bool continueOpen = false, bool stomp = false)
    {
        StompWindow = stomp;
        landedAt = -1f;
        if (stomp && !rightToes) rightToes = owner.animator.GetBoneTransform(HumanBodyBones.RightToes);
        if (!continueOpen || !window.enabled) hasPrevious = false;
    }

    /// <summary>动画和手腕完成更新后读取本帧实际显示的剑位。</summary>
    private void LateUpdate()
    {
        Sample();
        sampledInRender = true;
    }

    /// <summary>一幅画面内执行多个物理步时，补读中间步骤的姿势。</summary>
    private void FixedUpdate()
    {
        if (!sampledInRender) Sample();
        sampledInRender = false;
    }

    /// <summary>按可见刀身返回靠护手一端的球心、朝向和两球心间距，检测和面板显示共用。</summary>
    internal Pose ReadCapsule(out float axisLength)
    {
        // 护手前的刃根需要完整宽度。根部球心对准刃根，另一端的圆头止于可见剑尖。
        float bladeLength = window.size.y * Mathf.Abs(window.transform.lossyScale.y);
        axisLength = bladeLength - BladeRadius;
        return new Pose(transform.TransformPoint(bladeCenter) + transform.up * (bladeLength * .5f), transform.rotation);
    }

    /// <summary>关闭窗口时清空轨迹。开窗时按球心平移和剑尖转过的弧长，在前后姿势之间检测同一个胶囊。</summary>
    private void Sample()
    {
        if (!window.gameObject.activeInHierarchy) { hasPrevious = false; return; }
        if (StompWindow)
        {
            SampleStomp();
            return;
        }
        if (!window.enabled)
        {
            hasPrevious = false;
#if UNITY_EDITOR
            if (!sampledInRender && BossAttackAudit.ObserveClosed(owner.Actor))
            {
                var pose = ReadCapsule(out float closedLength);
                int count = Overlaps(gameObject.scene.GetPhysicsScene(), pose.position,
                    pose.position - pose.rotation * Vector3.up * closedLength);
                for (int i = 0; i < count; i++)
                    if (contacts[i].TryGetComponent<BattleManager>(out var receiver))
                        BossAttackAudit.Contact(owner.Actor, receiver.actorManager, false);
            }
#endif
            return;
        }
        var current = ReadCapsule(out float axisLength);
        if (!hasPrevious) previous = current;
        if (hasPrevious && current.position == previous.position && current.rotation == previous.rotation && sampledInRender) return;
        float travel = Vector3.Distance(previous.position, current.position) +
            Quaternion.Angle(previous.rotation, current.rotation) * Mathf.Deg2Rad * axisLength;
        int steps = Mathf.Max(1, Mathf.CeilToInt(travel / .12f));
        var scene = gameObject.scene.GetPhysicsScene();
        for (int step = 1; step <= steps; step++)
        {
            float t = step / (float)steps;
            Quaternion rotation = Quaternion.Slerp(previous.rotation, current.rotation, t);
            Vector3 root = Vector3.Lerp(previous.position, current.position, t);
            Vector3 tip = root - rotation * Vector3.up * axisLength;
            int count = Overlaps(scene, root, tip);
            for (int i = 0; i < count; i++)
            {
                if (!contacts[i].TryGetComponent<BattleManager>(out var receiver)) continue;
                var target = receiver.actorManager;
                bool ignored = Physics.GetIgnoreLayerCollision(window.gameObject.layer, contacts[i].gameObject.layer) ||
                    Physics.GetIgnoreCollision(window, contacts[i]);
                bool canHit = !ignored && owner.CanSweepTarget(target);
#if UNITY_EDITOR
                BossAttackAudit.Contact(owner.Actor, target, true, ignored ? "物理碰撞层或碰撞体被忽略" :
                    !canHit ? owner.SweepRejection(target) : null);
#endif
                if (canHit) receiver.ReceiveBladeContact(window, owner.Actor.weaponManager.weaponControllerRight, (root + tip) * .5f);
            }
        }
        previous = current;
        hasPrevious = true;
    }
    /// <summary>脚掌接地后将判定固定在该地表，半径内的目标按普通受击规则结算一次。</summary>
    private void SampleStomp()
    {
        if (landedAt < 0f)
        {
            if (!rightToes || !Physics.Raycast(rightToes.position + Vector3.up * .22f, Vector3.down,
                    out var hit, .27f, groundMask, QueryTriggerInteraction.Ignore)) return;
            StompGround = hit;
            landedAt = Time.time;
            owner.PlayStompImpact(hit);
#if UNITY_EDITOR
            BossAttackAudit.OpenStomp(owner.Actor);
#endif
        }
        var ground = StompGround;
        Vector3 center = ground.point + ground.normal * (StompHeight * .5f);
        float radius = StompRadius;
        var half = new Vector3(radius, StompHeight * .5f, radius);
        var rotation = Quaternion.FromToRotation(Vector3.up, ground.normal);
        var scene = gameObject.scene.GetPhysicsScene();
        int count;
        while ((count = scene.OverlapBox(center, half, contacts, rotation, sensorMask, QueryTriggerInteraction.Collide)) == contacts.Length)
            System.Array.Resize(ref contacts, contacts.Length * 2);
        for (int i = 0; i < count; i++)
        {
            var other = contacts[i];
            if (!other.TryGetComponent<BattleManager>(out var receiver) || receiver.actorManager == owner.Actor) continue;
            Vector3 point = other.ClosestPoint(center);
            Vector3 outward = Vector3.ProjectOnPlane(point - ground.point, ground.normal);
            if (outward.sqrMagnitude > radius * radius) continue;
            bool ignored = Physics.GetIgnoreCollision(window, other) || Physics.GetIgnoreLayerCollision(window.gameObject.layer, other.gameObject.layer);
#if UNITY_EDITOR
            BossAttackAudit.Contact(owner.Actor, receiver.actorManager, true, ignored ? "物理碰撞被忽略" : null);
#endif
            if (!ignored && owner.CanSweepTarget(receiver.actorManager))
                receiver.actorManager.TryDamage(owner.Actor.weaponManager.weaponControllerRight, false, point, (outward + ground.normal * .2f).normalized);
        }
    }
    /// <summary>查询真实身体传感器，缓冲区写满时扩容后重查。</summary>
    private int Overlaps(PhysicsScene scene, Vector3 root, Vector3 tip)
    {
        int count;
        while ((count = scene.OverlapCapsule(root, tip, BladeRadius, contacts, sensorMask, QueryTriggerInteraction.Collide)) == contacts.Length)
            System.Array.Resize(ref contacts, contacts.Length * 2);
        return count;
    }

}
