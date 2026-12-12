using UnityEngine;

/// <summary>
/// 控制北教堂礼拜木长椅在受到武器挥击、玩家翻滚后跳或首领冲撞时立即碎裂为六块断木，并在断木落稳后移除物理组件、只保留静态战场残骸。
/// </summary>
public sealed class BreakableCathedralPew : MonoBehaviour
{
    /// <summary>完整长椅平时显示的网格渲染器数组；长椅碎裂当帧全部关闭显示。</summary>
    [Header("完整长椅与阻挡碰撞引用")]
    [SerializeField]
    private MeshRenderer[] intactRenderers;

    /// <summary>完整长椅平时阻挡角色正常步行的实体碰撞体数组；长椅碎裂当帧立即停用并销毁。</summary>
    [SerializeField]
    private Collider[] blockingColliders;

    /// <summary>长椅根节点上略大于实体碰撞盒的身体触发器，用于在玩家翻滚或首领冲锋撞上实体盒前提前触发碎裂。</summary>
    [SerializeField]
    private BoxCollider bodyRollTrigger;

    /// <summary>挂载在Sensor层上的子物体传感器，用于接收Weapon层武器碰撞盒的挥击触发；长椅碎裂当帧停用并销毁。</summary>
    [SerializeField]
    private GameObject weaponSensorObject;

    /// <summary>挂载在长椅根节点上的运动学刚体，用于把根物体与子传感器的触发回调汇总到本脚本；长椅碎裂后销毁。</summary>
    [SerializeField]
    private Rigidbody rootKinematicBody;

    /// <summary>平时处于隐藏状态的预置六块断木父节点；长椅碎裂当帧激活并释放断木刚体。</summary>
    [Header("预置六块断木与1A收尾配置")]
    [SerializeField]
    private GameObject debrisGroupRoot;

    /// <summary>预置六块断木各自的刚体数组；碎裂时赋予飞散初速度，落稳收尾时全部销毁。</summary>
    [SerializeField]
    private Rigidbody[] debrisBodies;

    /// <summary>预置六块断木各自的碰撞体数组；已排除玩家与敌人碰撞层，落稳收尾时全部销毁以保留零开销视觉残骸。</summary>
    [SerializeField]
    private Collider[] debrisColliders;

    /// <summary>碎裂瞬间在受击点短促喷射木屑与灰尘颗粒所使用的无光照粒子材质。</summary>
    [SerializeField]
    private Material splinterParticleMaterial;

    /// <summary>断木飞散落地后保留物理模拟的秒数；到达该时间后执行方案1A收尾，移除断木全部刚体与碰撞体。</summary>
    [SerializeField, Min(0.5f)]
    private float settleDurationSeconds = 2.2f;

    /// <summary>记录当前长椅是否已经触发过碎裂，防止同一帧内多个碰撞盒重复执行打碎流程。</summary>
    private bool isBroken;

    /// <summary>Unity在场景加载时调用，确保尚未被打碎的长椅保持预置断木块组隐藏，不产生空闲物理开销。</summary>
    private void Awake()
    {
        if (!isBroken && debrisGroupRoot != null && debrisGroupRoot.activeSelf)
        {
            debrisGroupRoot.SetActive(false);
        }
    }

    /// <summary>当武器碰撞盒或角色胶囊体首次进入长椅传感器时调用，满足武器命中、玩家闪避或首领冲撞条件时立即打碎长椅。</summary>
    private void OnTriggerEnter(Collider other)
    {
        TryShatterFromCollider(other);
    }

    /// <summary>当玩家或首领贴靠在长椅旁原地按下翻滚、后跳或发起冲刺攻击时持续检测，确保动作起手第一物理步即刻打碎长椅而不卡顿。</summary>
    private void OnTriggerStay(Collider other)
    {
        TryShatterFromCollider(other);
    }

#if UNITY_EDITOR
    /// <summary>供场景构建器在编辑器生成长椅时一次性写入完整渲染器、双层传感器、预置六块断木与木屑材质引用。</summary>
    public void ConfigureEditorBindings(
        MeshRenderer[] renderers,
        Collider[] solidColliders,
        BoxCollider rollTrigger,
        GameObject sensorObject,
        Rigidbody kinematicBody,
        GameObject debrisRoot,
        Rigidbody[] bodies,
        Collider[] colliders,
        Material particleMaterial,
        float settleSeconds = 2.2f)
    {
        intactRenderers = renderers;
        blockingColliders = solidColliders;
        bodyRollTrigger = rollTrigger;
        weaponSensorObject = sensorObject;
        rootKinematicBody = kinematicBody;
        debrisGroupRoot = debrisRoot;
        debrisBodies = bodies;
        debrisColliders = colliders;
        splinterParticleMaterial = particleMaterial;
        settleDurationSeconds = settleSeconds;
    }
#endif

    /// <summary>检查进入触发区的碰撞体是否属于有效挥击中的武器、正在翻滚或后跳的玩家，或正在移动出招的首领，并在满足条件时计算冲击方向后执行打碎。</summary>
    private void TryShatterFromCollider(Collider other)
    {
        if (isBroken || other == null)
        {
            return;
        }

        // 第一类触发：玩家或首领在攻击伤害窗口内启用的Weapon标签武器碰撞盒扫过长椅传感器。
        if (other.CompareTag("Weapon"))
        {
            Vector3 hitPoint = other.ClosestPoint(transform.position);
            WeaponController weaponController = other.GetComponentInParent<WeaponController>();
            Vector3 swingDir = weaponController != null ? weaponController.GetSwingDirection(hitPoint) : Vector3.zero;

            // 将刀刃挥动切向与“由攻击者指向长椅”的水平方向混合，避免竖劈或刺击时木块只往原地上下跳。
            if (weaponController != null &&
                weaponController.weaponManager != null &&
                weaponController.weaponManager.actorManager != null)
            {
                Vector3 awayFromAttacker = transform.position - weaponController.weaponManager.actorManager.transform.position;
                awayFromAttacker.y = 0f;
                if (awayFromAttacker.sqrMagnitude > 0.001f)
                {
                    awayFromAttacker.Normalize();
                    swingDir = swingDir.sqrMagnitude > 0.01f
                        ? (swingDir * 0.65f + awayFromAttacker * 0.55f).normalized
                        : awayFromAttacker;
                }
            }

            Shatter(hitPoint, swingDir, 1.0f);
            return;
        }

        // 第二类触发只接受角色本体的非触发胶囊碰撞体，忽略锁定探测球或仇恨感知区等触发器。
        if (other.isTrigger)
        {
            return;
        }

        ActorController actor = other.GetComponentInParent<ActorController>();
        if (actor == null || actor.IsDead)
        {
            return;
        }

        // 玩家角色：普通步行与奔跑保留长椅阻挡，仅在进入或正在过渡到翻滚（Roll）与后跳（BackJump）时撞碎长椅。
        if (actor is PlayerController || actor.CompareTag("Player"))
        {
            if (!IsPlayerRollingOrBackstepping(actor, out bool isBackstep))
            {
                return;
            }

            Vector3 evadeDir = ResolveActorHorizontalImpactDirection(actor, other.attachedRigidbody, isBackstep);
            Shatter(other.ClosestPoint(transform.position), evadeDir, 0.92f);
            return;
        }

        // 教堂首领或重型敌人：移动追击、侧闪、跃劈或挥剑突进接触长椅时直接撞碎，避免首领被家具卡住走位。
        if (ShouldBossBodyCrushPew(actor, other.attachedRigidbody))
        {
            Vector3 crushDir = ResolveActorHorizontalImpactDirection(actor, other.attachedRigidbody, false);
            Shatter(other.ClosestPoint(transform.position), crushDir, 1.25f);
        }
    }

    /// <summary>读取玩家动画控制器第0层当前状态及过渡目标，判断玩家是否正处于翻滚（Roll）或后跳（BackJump）动作中。</summary>
    private static bool IsPlayerRollingOrBackstepping(ActorController actor, out bool isBackstep)
    {
        isBackstep = false;
        Animator anim = actor.animator;
        if (anim == null)
        {
            return false;
        }

        AnimatorStateInfo current = anim.GetCurrentAnimatorStateInfo(0);
        if (current.IsName("Roll"))
        {
            return true;
        }
        if (current.IsName("BackJump"))
        {
            isBackstep = true;
            return true;
        }

        if (anim.IsInTransition(0))
        {
            AnimatorStateInfo next = anim.GetNextAnimatorStateInfo(0);
            if (next.IsName("Roll"))
            {
                return true;
            }
            if (next.IsName("BackJump"))
            {
                isBackstep = true;
                return true;
            }
        }

        return false;
    }

    /// <summary>判断大剑首领或魔像首领当前是否处于出招、跳跃、侧闪或实际水平移动状态；静止待机时不无故压碎身旁长椅。</summary>
    private static bool ShouldBossBodyCrushPew(ActorController actor, Rigidbody actorBody)
    {
        float horizontalSpeedSqr = 0f;
        if (actorBody != null)
        {
            Vector3 vel = actorBody.linearVelocity;
            horizontalSpeedSqr = vel.x * vel.x + vel.z * vel.z;
        }

        if (actor is GreatswordEnemyController greatswordBoss)
        {
            return !greatswordBoss.IsReadyForMove || horizontalSpeedSqr > 0.09f;
        }

        if (actor is GolemEnemyController golemBoss)
        {
            return (!golemBoss.IsReady && !golemBoss.IsStaggered) || horizontalSpeedSqr > 0.09f;
        }

        return false;
    }

    /// <summary>优先根据角色刚体当前水平速度方向计算撞击推力方向；起手首帧速度尚未建立时回退为模型朝向或角色指向长椅的方向。</summary>
    private Vector3 ResolveActorHorizontalImpactDirection(ActorController actor, Rigidbody actorBody, bool invertModelForward)
    {
        if (actorBody != null)
        {
            Vector3 horizontalVel = new Vector3(actorBody.linearVelocity.x, 0f, actorBody.linearVelocity.z);
            if (horizontalVel.sqrMagnitude > 0.04f)
            {
                return horizontalVel.normalized;
            }
        }

        Vector3 awayFromActor = transform.position - actor.transform.position;
        awayFromActor.y = 0f;

        if (actor.PlayerModel != null)
        {
            Vector3 modelDir = invertModelForward ? -actor.PlayerModel.transform.forward : actor.PlayerModel.transform.forward;
            modelDir.y = 0f;
            if (modelDir.sqrMagnitude > 0.01f)
            {
                return awayFromActor.sqrMagnitude > 0.01f
                    ? (modelDir.normalized * 0.7f + awayFromActor.normalized * 0.3f).normalized
                    : modelDir.normalized;
            }
        }

        return awayFromActor.sqrMagnitude > 0.001f ? awayFromActor.normalized : transform.forward;
    }

    /// <summary>在碰撞当帧隐藏完整长椅、撤销全部阻挡与传感器、激活六块断木刚体向外飞散并喷出木屑，随后预约方案1A落稳静态化收尾。</summary>
    private void Shatter(Vector3 hitPoint, Vector3 impactDirection, float forceScale)
    {
        isBroken = true;

        // 1. 隐藏完整长椅网格，并在同一物理步内关闭全部实体阻挡与触发器，确保玩家翻滚和首领冲锋零阻力穿过。
        if (intactRenderers != null)
        {
            for (int i = 0; i < intactRenderers.Length; i++)
            {
                if (intactRenderers[i] != null)
                {
                    intactRenderers[i].enabled = false;
                }
            }
        }

        if (bodyRollTrigger != null)
        {
            bodyRollTrigger.enabled = false;
            Destroy(bodyRollTrigger);
        }

        if (blockingColliders != null)
        {
            for (int i = 0; i < blockingColliders.Length; i++)
            {
                if (blockingColliders[i] != null)
                {
                    blockingColliders[i].enabled = false;
                    Destroy(blockingColliders[i]);
                }
            }
        }

        if (weaponSensorObject != null)
        {
            weaponSensorObject.SetActive(false);
            Destroy(weaponSensorObject);
        }

        if (rootKinematicBody != null)
        {
            Destroy(rootKinematicBody);
        }

        // 2. 激活预置的六块深胡桃木断块，按冲击主方向叠加横向外扩与适度仰角，模拟厚重实木家具断裂翻滚落地。
        Vector3 mainDir = new Vector3(impactDirection.x, 0f, impactDirection.z);
        if (mainDir.sqrMagnitude < 0.001f)
        {
            mainDir = transform.forward;
            mainDir.y = 0f;
        }
        mainDir.Normalize();

        if (debrisGroupRoot != null)
        {
            // 解除断木父组与可能带非均匀缩放的长椅根节点的父子关系，挂到同级容器下以保持1:1正交碰撞盒。
            if (transform.parent != null)
            {
                debrisGroupRoot.transform.SetParent(transform.parent, true);
            }
            debrisGroupRoot.name = $"{name}_断木残骸组";
            debrisGroupRoot.SetActive(true);
        }

        if (debrisBodies != null)
        {
            for (int i = 0; i < debrisBodies.Length; i++)
            {
                Rigidbody plankBody = debrisBodies[i];
                if (plankBody == null)
                {
                    continue;
                }

                plankBody.isKinematic = false;
                Vector3 radial = plankBody.worldCenterOfMass - hitPoint;
                radial.y = 0f;
                Vector3 outwardDir = radial.sqrMagnitude > 0.002f
                    ? radial.normalized
                    : ((i % 2 == 0 ? -1f : 1f) * transform.right);

                float forwardSpeed = Random.Range(2.4f, 3.8f) * forceScale;
                float outwardSpeed = Random.Range(1.3f, 2.4f) * forceScale;
                float upwardSpeed = Random.Range(1.25f, 2.25f) * Mathf.Clamp(forceScale, 0.85f, 1.2f);

                plankBody.linearVelocity = mainDir * forwardSpeed + outwardDir * outwardSpeed + Vector3.up * upwardSpeed;
                plankBody.angularVelocity = new Vector3(
                    Random.Range(-5.5f, 5.5f),
                    Random.Range(-4.2f, 4.2f),
                    Random.Range(-5.5f, 5.5f));
            }
        }

        // 3. 在受击点生成一次短促的深色木屑与灰烬扬尘粒子，1.1秒后自动销毁临时特效节点。
        SpawnWoodSplinterBurst(hitPoint, mainDir);

        // 4. 方案1A收尾：等待断木在教堂石板地面弹跳落稳后，移除刚体与碰撞体，永久保留纯视觉木块残骸。
        Invoke(nameof(SettleDebrisAsStaticRemnants), settleDurationSeconds);
    }

    /// <summary>在断木落稳后停止并销毁六块断木上的全部刚体与碰撞体，最后销毁本控制脚本，使残骸以零物理开销永久留在地面上。</summary>
    private void SettleDebrisAsStaticRemnants()
    {
        if (debrisColliders != null)
        {
            for (int i = 0; i < debrisColliders.Length; i++)
            {
                Collider col = debrisColliders[i];
                if (col != null)
                {
                    col.enabled = false;
                    Destroy(col);
                }
            }
        }

        if (debrisBodies != null)
        {
            for (int i = 0; i < debrisBodies.Length; i++)
            {
                Rigidbody body = debrisBodies[i];
                if (body != null)
                {
                    body.isKinematic = true;
                    Destroy(body);
                }
            }
        }

        Destroy(this);
    }

    /// <summary>在长椅碎裂点创建一次性世界空间木屑粒子节点，短促喷出深褐色碎木片并在播放完毕后自动销毁。</summary>
    private void SpawnWoodSplinterBurst(Vector3 hitPoint, Vector3 mainDir)
    {
        if (splinterParticleMaterial == null)
        {
            return;
        }

        GameObject burstObject = new GameObject("木长椅碎屑飞散特效");
        burstObject.transform.position = hitPoint + Vector3.up * 0.25f;
        burstObject.transform.rotation = Quaternion.LookRotation(mainDir + Vector3.up * 0.35f);

        ParticleSystem ps = burstObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.loop = false;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = 0.75f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.38f, 0.72f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.4f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = 1.35f;
        main.maxParticles = 24;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.24f, 0.16f, 0.10f, 0.92f),
            new Color(0.42f, 0.33f, 0.24f, 0.75f));

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 20) });

        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 46f;
        shape.radius = 0.28f;

        ParticleSystem.SizeOverLifetimeModule sizeOverLifetime = ps.sizeOverLifetime;
        sizeOverLifetime.enabled = true;
        sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));

        ParticleSystemRenderer psRenderer = burstObject.GetComponent<ParticleSystemRenderer>();
        psRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        psRenderer.sharedMaterial = splinterParticleMaterial;
        psRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        psRenderer.receiveShadows = false;

        ps.Play();
        Destroy(burstObject, 1.1f);
    }
}
