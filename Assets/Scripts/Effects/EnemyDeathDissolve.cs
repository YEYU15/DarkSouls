using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>敌人或首领死亡后等待死亡动画与二阶段火焰褪去完成，再播放消融与火星，最后隐藏角色；休息或复活时由场景重载重新生成。</summary>
public class EnemyDeathDissolve : MonoBehaviour
{
    /// <summary>敌人或首领模型上的Animator，用于确认普通死亡或处决倒地死亡已经完整播放一次。</summary>
    [SerializeField]
    private Animator animator = null;

    /// <summary>同一角色的正式消融组件，负责身体与装备的独立材质进度；首领可在火焰褪尽后按运行时材质动态构建。</summary>
    [SerializeField]
    private CharacterDissolve dissolve = null;

    /// <summary>首领运行时生成余烬子节点所挂载的模型根对象；Inspector预先配置dissolve的普通敌人不使用该字段。</summary>
    private GameObject runtimeModelRoot = null;

    /// <summary>首领消融模板材质的静态缓存；在ConfigureForBoss时异步预加载，避免死亡消融当帧同步读取硬盘卡顿。</summary>
    private static Material cachedBossDissolveTemplate = null;

    /// <summary>首领火星粒子材质的静态缓存；在ConfigureForBoss时异步预加载。</summary>
    private static Material cachedBossSparkMaterial = null;

    /// <summary>正在异步加载首领消融模板材质的请求，避免多个实例重复发起异步加载。</summary>
    private static ResourceRequest pendingTemplateRequest = null;

    /// <summary>正在异步加载首领火星材质的请求。</summary>
    private static ResourceRequest pendingSparkRequest = null;

    /// <summary>供大剑首领在Awake阶段登记模型Animator与模型根节点，并启动消融模板材质异步预加载，保持存活期间原有PBR和二阶段火焰材质不受影响。</summary>
    public void ConfigureForBoss(Animator targetAnimator, GameObject modelRoot)
    {
        animator = targetAnimator;
        runtimeModelRoot = modelRoot;
        BeginPreloadBossDissolveAssets();
    }

    /// <summary>启动首领消融与火星模板材质的异步加载，让硬盘读取在进入场景阶段完成，不阻塞首领死亡当帧。</summary>
    private static void BeginPreloadBossDissolveAssets()
    {
        if (cachedBossDissolveTemplate == null && pendingTemplateRequest == null)
            pendingTemplateRequest = Resources.LoadAsync<Material>("Effects/BossDissolveTemplate");
        if (cachedBossSparkMaterial == null && pendingSparkRequest == null)
            pendingSparkRequest = Resources.LoadAsync<Material>("Effects/BossDissolveSpark");
    }

    /// <summary>收口已发起的异步加载结果；若尚未发起请求则同步兜底读取。</summary>
    private static bool TryResolvePreloadedAssets(out Material dissolveTemplate, out Material sparkMaterial)
    {
        if (cachedBossDissolveTemplate == null && pendingTemplateRequest != null && pendingTemplateRequest.isDone)
        {
            cachedBossDissolveTemplate = pendingTemplateRequest.asset as Material;
            pendingTemplateRequest = null;
        }
        if (cachedBossSparkMaterial == null && pendingSparkRequest != null && pendingSparkRequest.isDone)
        {
            cachedBossSparkMaterial = pendingSparkRequest.asset as Material;
            pendingSparkRequest = null;
        }

        if (cachedBossDissolveTemplate == null && pendingTemplateRequest == null)
            cachedBossDissolveTemplate = Resources.Load<Material>("Effects/BossDissolveTemplate");
        if (cachedBossSparkMaterial == null && pendingSparkRequest == null)
            cachedBossSparkMaterial = Resources.Load<Material>("Effects/BossDissolveSpark");

        dissolveTemplate = cachedBossDissolveTemplate;
        sparkMaterial = cachedBossSparkMaterial;
        return dissolveTemplate != null && sparkMaterial != null;
    }

    /// <summary>ActorManager.Die在敌人或首领死亡时调用，开始等待死亡动画与火焰褪去；离开镜头后仍更新动画，保证消融时序继续执行。</summary>
    public void PlayAfterDeath()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();
        if (animator != null)
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        StartCoroutine(DissolveAfterAnimation());
    }

    /// <summary>PlayAfterDeath启动的协程：等待死亡动画与首领二阶段火焰全部褪尽，停止控制和碰撞，播放消融，再等最后出生的火星消散后隐藏角色。</summary>
    private IEnumerator DissolveAfterAnimation()
    {
        // 若首领尚未预先绑定消融组件，利用死亡动画和火焰渐隐的数秒空闲时间分帧准备粒子节点，
        // 避免把资源读取、组件挂载、网格烘焙与材质切换全部挤在消融开始同一帧造成单帧大卡顿。
        Renderer[] stagedRenderers = null;
        DissolveEmbers[] stagedEmitters = null;
        int buildStep = dissolve == null ? 0 : 99;
        SkinnedMeshRenderer stagedCapeSkin = null;
        SkinnedMeshRenderer stagedChestSkin = null;
        SkinnedMeshRenderer stagedFallbackSkin = null;
        List<DissolveEmbers> emitterBuilder = null;
        Transform modelRoot = runtimeModelRoot != null ? runtimeModelRoot.transform : transform;
        if (buildStep == 0)
            BeginPreloadBossDissolveAssets();

        // 等基础层进入死亡状态，再等播放进度达到1。
        // normalizedTime是动画播放比例，达到1表示完整播放一次；不使用固定秒数猜动画长度。
        if (animator != null)
        {
            while (true)
            {
                AdvanceRuntimeBossDissolveBuild(
                    ref buildStep,
                    modelRoot,
                    ref stagedRenderers,
                    ref stagedCapeSkin,
                    ref stagedChestSkin,
                    ref stagedFallbackSkin,
                    ref emitterBuilder,
                    ref stagedEmitters);

                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (IsDeathAnimationState(state) && state.normalizedTime >= 1f)
                    break;
                // 只等一帧。这一帧检查条件不满足，就让出去，下一帧再检查
                yield return null;
            }
        }

        // 若首领在二阶段带有剑火、衣甲铁环余烬或左眼红火，必须先等火焰平滑褪尽，再开始本体消融。
        while (AreBossFlamesFadingOut())
        {
            AdvanceRuntimeBossDissolveBuild(
                ref buildStep,
                modelRoot,
                ref stagedRenderers,
                ref stagedCapeSkin,
                ref stagedChestSkin,
                ref stagedFallbackSkin,
                ref emitterBuilder,
                ref stagedEmitters);
            yield return null;
        }

        // 如果死亡动画极短导致分帧构建尚未跑完，每帧推进完剩余步骤，避免把所有初始化挤在同一帧。
        while (buildStep < 4)
        {
            AdvanceRuntimeBossDissolveBuild(
                ref buildStep,
                modelRoot,
                ref stagedRenderers,
                ref stagedCapeSkin,
                ref stagedChestSkin,
                ref stagedFallbackSkin,
                ref emitterBuilder,
                ref stagedEmitters);
            if (buildStep < 4)
                yield return null;
        }

        // 死亡姿势与火焰渐隐均已完成，不再运行角色的移动代码，也不让消融中的尸体挡住玩家。
        // 先停控制器再把刚体设为运动学，避免控制器继续向运动学刚体写入速度。
        if (TryGetComponent(out ActorController controller))
            controller.enabled = false;
        if (TryGetComponent(out Rigidbody rb))
            rb.isKinematic = true;
        foreach (Collider bodyCollider in GetComponentsInChildren<Collider>())
            bodyCollider.enabled = false;

        if (buildStep == 4)
        {
            if (!FinalizeRuntimeBossDissolve(stagedRenderers, stagedEmitters))
            {
                gameObject.SetActive(false);
                yield break;
            }
        }
        else if (dissolve == null)
        {
            gameObject.SetActive(false);
            yield break;
        }

        dissolve.PlayDissolve();
        while (dissolve.DissolveAmount < 1f)
            yield return null;

        // 消融结束时停止出生，但已有火星仍需飘散；使用原生模块配置的最长寿命等待，不额外维护另一份秒数。
        // 明确读取余烬节点，不能误取同一角色新增加的血液粒子系统。
        DissolveEmbers emberNode = GetComponentInChildren<DissolveEmbers>();
        if (emberNode != null && emberNode.TryGetComponent(out ParticleSystem sparks))
            yield return new WaitForSeconds(sparks.main.startLifetime.constantMax);

        // 同时隐藏身体、装备、传感器和火星；当前复活由重载场景完成，不在这里重新启用尸体。
        gameObject.SetActive(false);
    }

    /// <summary>判断基础层当前动画状态是否属于普通死亡、背刺处决死亡、正面处决死亡或首领配对处决死亡。</summary>
    private static bool IsDeathAnimationState(AnimatorStateInfo state)
    {
        return state.IsName("Die")
            || state.IsName("BackstabDeath")
            || state.IsName("RiposteDeath")
            || state.IsName("Execution_Target_01")
            || state.IsName("Execution_Target_02")
            || state.IsName("Execution_Target_03");
    }

    /// <summary>检查首领身上的大剑刃火、衣甲铁环余烬或左眼火焰是否仍在死亡渐隐过程中。</summary>
    private bool AreBossFlamesFadingOut()
    {
        if (TryGetComponent(out GreatswordBladeFire bladeFire) && bladeFire.IsFadingOut)
            return true;
        if (TryGetComponent(out GreatswordArmorEmbers armorEmbers) && armorEmbers.IsFadingOut)
            return true;
        if (TryGetComponent(out GreatswordLeftEyeFire eyeFire) && eyeFire.IsFadingOut)
            return true;
        return false;
    }

    /// <summary>分帧推进首领消融组件与两路余烬节点的准备工作：每帧最多执行一个重步骤，不修改首领当前材质。</summary>
    private void AdvanceRuntimeBossDissolveBuild(
        ref int buildStep,
        Transform root,
        ref Renderer[] stagedRenderers,
        ref SkinnedMeshRenderer capeSkin,
        ref SkinnedMeshRenderer chestSkin,
        ref SkinnedMeshRenderer fallbackSkin,
        ref List<DissolveEmbers> emitterBuilder,
        ref DissolveEmbers[] stagedEmitters)
    {
        if (buildStep >= 4) return;

        // 步骤 0：等待预加载的模板材质就绪（异步请求仍在读盘时本帧直接返回，不阻塞主线程）。
        if (buildStep == 0)
        {
            if (pendingTemplateRequest != null && !pendingTemplateRequest.isDone) return;
            if (pendingSparkRequest != null && !pendingSparkRequest.isDone) return;
            if (!TryResolvePreloadedAssets(out _, out _))
            {
                buildStep = 99;
                return;
            }
            buildStep = 1;
            return;
        }

        // 步骤 1：收集有效渲染器并挂载 CharacterDissolve（此时不替换原有材质）。
        if (buildStep == 1)
        {
            CollectBossDissolveRenderers(out stagedRenderers, out capeSkin, out chestSkin, out fallbackSkin);
            if (stagedRenderers.Length == 0)
            {
                buildStep = 99;
                return;
            }

            if (dissolve == null)
                dissolve = gameObject.AddComponent<CharacterDissolve>();
            emitterBuilder = new List<DissolveEmbers>(2);
            buildStep = 2;
            return;
        }

        // 步骤 2：创建第一路余烬节点（披风），先保持组件停用不跑 LateUpdate。
        if (buildStep == 2)
        {
            if (capeSkin != null)
                emitterBuilder.Add(CreateRuntimeEmberEmitter(root, "Dissolve Embers Cape", dissolve, capeSkin, cachedBossSparkMaterial, 640f));
            buildStep = 3;
            return;
        }

        // 步骤 3：创建第二路余烬节点（胸甲或回退网格），至此全部耗时初始化均已分帧完成。
        if (buildStep == 3)
        {
            if (chestSkin != null)
                emitterBuilder.Add(CreateRuntimeEmberEmitter(root, "Dissolve Embers Armor", dissolve, chestSkin, cachedBossSparkMaterial, 560f));
            if (emitterBuilder.Count == 0 && fallbackSkin != null)
                emitterBuilder.Add(CreateRuntimeEmberEmitter(root, "Dissolve Embers Body", dissolve, fallbackSkin, cachedBossSparkMaterial, 680f));
            stagedEmitters = emitterBuilder.ToArray();
            buildStep = 4;
        }
    }

    /// <summary>收集首领全身盔甲披风及右手W16大剑的不透明渲染器，并挑选披风与胸甲作为余烬取样蒙皮。</summary>
    private void CollectBossDissolveRenderers(
        out Renderer[] validRenderersArray,
        out SkinnedMeshRenderer capeSkin,
        out SkinnedMeshRenderer chestSkin,
        out SkinnedMeshRenderer largestFallbackSkin)
    {
        var validRenderers = new List<Renderer>(48);
        capeSkin = null;
        chestSkin = null;
        largestFallbackSkin = null;
        int largestVertCount = 0;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(false))
        {
            if (r == null || !r.enabled || (r is not SkinnedMeshRenderer && r is not MeshRenderer))
                continue;

            Material mat = r.sharedMaterial;
            if (mat == null || mat.renderQueue >= (int)RenderQueue.Transparent)
                continue;

            validRenderers.Add(r);

            if (r is SkinnedMeshRenderer skin && skin.sharedMesh != null)
            {
                if (skin.name == "SKM_K25_Cloack.002")
                    capeSkin = skin;
                else if (skin.name == "SKM_K25_Chest.001")
                    chestSkin = skin;

                int vc = skin.sharedMesh.vertexCount;
                if (vc > largestVertCount)
                {
                    largestVertCount = vc;
                    largestFallbackSkin = skin;
                }
            }
        }

        validRenderersArray = validRenderers.ToArray();
    }

    /// <summary>在死亡动画与二阶段火焰全部褪尽后，一次性完成材质实例切换并激活已分帧建好的余烬发射器。</summary>
    private bool FinalizeRuntimeBossDissolve(Renderer[] stagedRenderers, DissolveEmbers[] stagedEmitters)
    {
        if (dissolve == null || stagedRenderers == null || stagedRenderers.Length == 0)
            return false;
        if (!TryResolvePreloadedAssets(out Material dissolveTemplate, out _))
            return false;

        dissolve.PrepareRuntimeDissolve(stagedRenderers, dissolveTemplate, stagedEmitters ?? System.Array.Empty<DissolveEmbers>(), 3.2f);
        if (stagedEmitters != null)
        {
            for (int i = 0; i < stagedEmitters.Length; i++)
            {
                if (stagedEmitters[i] != null)
                    stagedEmitters[i].enabled = true;
            }
        }
        return true;
    }

    /// <summary>先在非激活子节点上挂载并配置DissolveEmbers字段，激活节点触发Awake创建原生火星粒子系统，再暂闭脚本待正式消融时启用。</summary>
    private static DissolveEmbers CreateRuntimeEmberEmitter(
        Transform parent,
        string nodeName,
        CharacterDissolve group,
        SkinnedMeshRenderer sourceSkin,
        Material sparkMaterial,
        float samplesPerSecond)
    {
        var node = new GameObject(nodeName) { layer = parent.gameObject.layer };
        node.SetActive(false);
        node.transform.SetParent(parent, false);
        DissolveEmbers emitter = node.AddComponent<DissolveEmbers>();
        emitter.Configure(group, sourceSkin, sparkMaterial, samplesPerSecond);
        node.SetActive(true);
        emitter.enabled = false;
        return emitter;
    }
}
