using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>在 W16 大剑兵的肩甲、衣甲和披风上点亮随网格运动的余烬。</summary>
[RequireComponent(typeof(GreatswordEnemyController))]
public sealed class GreatswordArmorEmbers : MonoBehaviour
{
    /// <summary>强化施力后到余烬开始亮起的时间，单位为秒。</summary>
    private const float Delay = .24f;

    /// <summary>余烬从暗到亮所用的时间，单位为秒。</summary>
    private const float FadeIn = .36f;

    /// <summary>余烬开始渐亮后，布面开始形成细小烧损前的间隔，单位为秒。</summary>
    private const float ClothBurnDelay = .44f;

    /// <summary>布面从开始烧损到达到遮罩范围上限的时间，单位为秒。</summary>
    private const float ClothBurnTime = 1.65f;

    /// <summary>首领死亡倒地期间衣甲余烬与铁光环火焰从当前亮度平滑褪尽的秒数。</summary>
    private const float ExtinguishSeconds = 1.15f;

    /// <summary>余烬 Shader 接收强化渐亮进度的属性。</summary>
    private static readonly int Ignition = Shader.PropertyToID("_EmberIgnition");

    /// <summary>布料 Shader 接收渐进烧损值的属性。</summary>
    private static readonly int ClothBurn = Shader.PropertyToID("_ClothBurnProgress");

    /// <summary>一个装备网格在点亮前后的材质配置。</summary>
    private struct Binding
    {
        /// <summary>需要点亮余烬的装备网格。</summary>
        public SkinnedMeshRenderer renderer;

        /// <summary>点亮前的材质槽，用于退出强化时恢复。</summary>
        public Material[] original;

        /// <summary>只替换已绘制灼烧遮罩的材质槽。</summary>
        public Material[] glowing;
    }

    /// <summary>提供强化施力、死亡和停用状态。</summary>
    private GreatswordEnemyController boss;

    /// <summary>此 Boss 使用的布料、金属余烬和铁环火焰材质。</summary>
    private readonly Material[] heated = new Material[9];

    /// <summary>随铁环蒙皮运动的外焰和贴合金属的热区，第一次点亮时建立。</summary>
    private SkinnedMeshRenderer halo;

    /// <summary>只记录此 Boss 上实际需要替换的装备网格。</summary>
    private readonly List<Binding> bindings = new(24);

    /// <summary>记录强化施力时的游戏时间。负值表示当前未强化。</summary>
    private float started = -1f;

    /// <summary>记录已换上余烬材质，便于在同一帧恢复原状。</summary>
    private bool lit;

    /// <summary>上次提交的点亮进度。达到满值后由 Shader 独立更新局部热芯。</summary>
    private float lastStrength = -1f;

    /// <summary>上次提交的布料烧损值。达到上限后保持轮廓。</summary>
    private float lastClothBurn = -1f;

    /// <summary>两肩和披风上缘共用的世界空间火星，死亡和停用时清除。</summary>
    private ParticleSystem sparks;

    /// <summary>随骨骼动作移动的左肩火星出生位置。</summary>
    private Transform leftShoulder;

    /// <summary>随骨骼动作移动的右肩火星出生位置。</summary>
    private Transform rightShoulder;

    /// <summary>下一颗火星可以脱离肩部的游戏时间。</summary>
    private float nextSpark;

    /// <summary>依次选择左肩、右肩和披风领口，避免在一处堆积。</summary>
    private int sparkAnchor;

    /// <summary>用于给每颗火星选择寿命、大小和运动方向，仅供本特效使用。</summary>
    private readonly System.Random sparkVariation = new();

    /// <summary>首领死亡后肩甲、披风与铁光环上的余烬火焰是否仍在渐隐褪去中，供死亡消融组件等待火焰先褪尽。</summary>
    public bool IsFadingOut => lit && boss != null && boss.IsDead && lastStrength > .001f;

    /// <summary>组件加入角色时获取控制器，首次点亮时才加载材质。</summary>
    private void Awake() => boss = GetComponent<GreatswordEnemyController>();

    /// <summary>施力后等待短暂延时，逐渐点亮余烬；死亡时先将衣甲余烬与铁光环火焰平滑褪尽，强化撤销时恢复原材质。</summary>
    private void LateUpdate()
    {
        if (!boss.ShowsEnrageEffects)
        {
            if (boss.IsDead && lit)
            {
                FadeOutAfterDeath();
                return;
            }
            Extinguish();
            return;
        }

        if (started < 0f) started = Time.time;
        float elapsed = Time.time - started - Delay;
        if (elapsed < 0f) return;

        if (!lit)
        {
            if (heated[0] == null && !BindMaterials()) return;
            foreach (var binding in bindings) binding.renderer.sharedMaterials = binding.glowing;
            if (sparks == null) CreateSparks();
            if (halo != null) halo.enabled = true;
            sparks.Play(false);
            nextSpark = Time.time + .31f;
            lit = true;
        }

        if (Time.time >= nextSpark) EmitSpark();

        float strength = Mathf.SmoothStep(0f, 1f, elapsed / FadeIn);
        if (strength != lastStrength)
        {
            lastStrength = strength;
            foreach (Material material in heated) material.SetFloat(Ignition, strength);
        }

        float progress = Mathf.SmoothStep(0f, 1f, (elapsed - ClothBurnDelay) / ClothBurnTime);
        if (progress == lastClothBurn) return;
        lastClothBurn = progress;
        heated[0].SetFloat(ClothBurn, progress);
        heated[2].SetFloat(ClothBurn, progress);
    }

    /// <summary>首次点亮时准备 Boss 自己的材质。缺少资源时保留原材质并停用组件。</summary>
    private bool BindMaterials()
    {
        string[] names = { "K25_MantleEmbers", "K25_ArmorEmbers", "K25_CapeEmbers", "K25_LimbsEmbers", "K25_RibbonEmbers",
            "K25_SkirtEmbers", "K25_MailEmbers", "K25_HaloFire", "K25_MailLinksEmbers" };
        var templates = new Material[names.Length];
        for (int i = 0; i < templates.Length; i++)
        {
            templates[i] = Resources.Load<Material>("Effects/" + names[i]);
            if (templates[i] != null) continue;
            Debug.LogError($"找不到装备余烬材质 Effects/{names[i]}。", this);
            enabled = false;
            return false;
        }
        for (int i = 0; i < templates.Length; i++) heated[i] = new Material(templates[i]);

        foreach (var renderer in boss.PlayerModel.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (renderer.name == "SKM_K25_Head.003") CreateHalo(renderer);
            int index = renderer.name switch
            {
                "SKM_K25_Cloack.001" => 0,
                "SKM_K25_Shoulder.001" or "SKM_K25_Chest.001" or "SKM_K25_Leg.004" => 1,
                "SKM_K25_Cloack.002" => 2,
                "SKM_K25_Arm.006" or "SKM_K25_Leg.001" or "SKM_K25_Leg.002" or "SKM_K25_Leg.003" => 3,
                "SKM_K25_Cloth.002" or "SKM_K25_Cloth.003" or "SKM_K25_Cloth.004" or "SKM_K25_Cloth.005" or "SKM_K25_Cloth.006" => 4,
                "SKM_K25_Cloth.008" or "SKM_K25_Cloth.009" or "SKM_K25_Cloth.010" or "SKM_K25_Cloth.011" => 5,
                "SKM_K25_ChainMail.001" or "SKM_K25_ChainMail.003" or "SKM_K25_ChainMail.004" or "SKM_K25_ChainMail.005" => 6,
                _ => -1
            };
            if (index < 0) continue;

            Material[] original = renderer.sharedMaterials;
            var glowing = (Material[])original.Clone();
            // 每张灼烧图使用对应的原装备图集。
            // ChainMail.001 的第二槽是手和下摆共用的一号金属图集，第一槽使用二号金属图集。
            int slot = renderer.name == "SKM_K25_ChainMail.001" ? 1 : 0;
            glowing[slot] = heated[index];
            if (slot == 1) glowing[0] = heated[8];
            bindings.Add(new Binding { renderer = renderer, original = original, glowing = glowing });
        }
        return true;
    }

    /// <summary>让外焰与热区使用铁环的骨骼和绑定姿势，动作中两者随原金属一起变形。</summary>
    private void CreateHalo(SkinnedMeshRenderer iron)
    {
        var ring = new GameObject("铁光环火焰") { layer = iron.gameObject.layer };
        ring.transform.SetParent(iron.transform, false);
        halo = ring.AddComponent<SkinnedMeshRenderer>();
        halo.sharedMesh = Resources.Load<Mesh>("Effects/K25_HaloFlames");
        halo.bones = iron.bones;
        halo.rootBone = iron.rootBone;
        halo.localBounds = iron.localBounds;
        halo.sharedMaterial = heated[7];
        halo.shadowCastingMode = ShadowCastingMode.Off;
        halo.receiveShadows = false;
        halo.enabled = false;
    }

    /// <summary>首次点亮时准备小火星。出生后使用世界坐标，升起途中逐渐降速和变暗。</summary>
    private void CreateSparks()
    {
        leftShoulder = boss.animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        rightShoulder = boss.animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        var emitter = new GameObject("衣甲火星") { layer = boss.PlayerModel.layer };
        emitter.transform.SetParent(transform, false);
        sparks = emitter.AddComponent<ParticleSystem>();
        sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = sparks.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 4;
        main.gravityModifier = .055f;

        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;

        // 火星离开肩部后轻微横向摆动，纵向速度仍由出生速度和重力决定。
        var drift = sparks.noise;
        drift.enabled = true;
        drift.separateAxes = true;
        drift.strengthX = .095f;
        drift.strengthY = .018f;
        drift.strengthZ = .075f;
        drift.frequency = .72f;
        drift.scrollSpeed = .25f;
        drift.quality = ParticleSystemNoiseQuality.Low;

        var lifetimeColor = sparks.colorOverLifetime;
        lifetimeColor.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(.71f, .24f, .12f), 1) },
            new[] { new GradientAlphaKey(.48f, 0), new GradientAlphaKey(1, .10f),
                new GradientAlphaKey(.58f, .40f), new GradientAlphaKey(0, 1) });
        lifetimeColor.color = fade;

        var lifetimeSize = sparks.sizeOverLifetime;
        lifetimeSize.enabled = true;
        lifetimeSize.size = new ParticleSystem.MinMaxCurve(1f,
            new AnimationCurve(new Keyframe(0f, .68f), new Keyframe(.17f, 1f),
                new Keyframe(.52f, .80f), new Keyframe(1f, .13f)));

        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Resources.Load<Material>("Effects/K25ArmorSpark");
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.18f;
        renderer.minParticleSize = .006f;
        renderer.velocityScale = .07f;
        renderer.cameraVelocityScale = 0f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    /// <summary>轮换在两肩和披风领口发出单颗余火，先向外上方飞，再减速熄灭。</summary>
    private void EmitSpark()
    {
        float rise = (float)sparkVariation.NextDouble();
        float scatter = (float)sparkVariation.NextDouble();
        Transform model = boss.PlayerModel.transform;
        Vector3 center = sparkAnchor == 0 ? leftShoulder.position : rightShoulder.position;
        Vector3 side = sparkAnchor == 0 ? -model.right : model.right;
        if (sparkAnchor == 2)
        {
            // 领口夹在两肩后方，由肩骨定位，披风下缘继续自由摆动。
            center = (leftShoulder.position + rightShoulder.position) * .5f - model.forward * .10f;
            side = -model.forward;
        }
        var spark = new ParticleSystem.EmitParams
        {
            position = center + side * (.081f + scatter * .047f) + Vector3.up * .069f - model.forward * .043f,
            velocity = Vector3.up * (.48f + rise * .35f) + side * (.16f + scatter * .21f) -
                model.forward * (.084f + .06f * rise),
            startSize = .080f + scatter * .050f,
            startLifetime = .50f + rise * .36f,
            startColor = new Color(1f, .48f + .25f * rise, .13f, .93f)
        };
        sparks.Emit(spark, 1);
        nextSpark = Time.time + .24f + .32f * scatter;
        sparkAnchor = (sparkAnchor + 1) % 3;
    }

    /// <summary>首领死亡倒地期间停止继续生成新肩部火星，并将衣甲余烬与铁光环火焰平滑褪至零，保留已烧损披风边轮廓等待消融接管。</summary>
    private void FadeOutAfterDeath()
    {
        if (sparks != null && sparks.isPlaying)
            sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);

        if (lastStrength <= 0f)
        {
            if (halo != null && halo.enabled) halo.enabled = false;
            return;
        }

        float current = Mathf.Max(0f, lastStrength);
        float next = Mathf.MoveTowards(current, 0f, Time.deltaTime / ExtinguishSeconds);
        lastStrength = next;
        foreach (Material material in heated)
        {
            if (material != null) material.SetFloat(Ignition, next);
        }

        if (next <= 0f && halo != null)
            halo.enabled = false;
    }

    /// <summary>恢复所有装备材质并清除本次施力计时，让下一次强化重新渐亮。</summary>
    private void Extinguish()
    {
        started = -1f;
        lastStrength = -1f;
        lastClothBurn = -1f;
        if (!lit) return;
        foreach (var binding in bindings)
            if (binding.renderer != null) binding.renderer.sharedMaterials = binding.original;
        if (sparks != null) sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (halo != null) halo.enabled = false;
        lit = false;
    }

    /// <summary>停用时去掉装备上的余烬。</summary>
    private void OnDisable() => Extinguish();

    /// <summary>销毁时释放此 Boss 专用的材质实例。</summary>
    private void OnDestroy()
    {
        foreach (Material material in heated)
            if (material != null) Destroy(material);
        if (sparks != null) Destroy(sparks.gameObject);
        if (halo != null) Destroy(halo.gameObject);
    }
}
