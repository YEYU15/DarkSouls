using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Serialization;

/// <summary>在强化施力时点燃 W16 大剑，随后让薄火跟随剑身。</summary>
public sealed class GreatswordBladeFire : MonoBehaviour
{
    /// <summary>从刃根点到剑尖的时长，单位为秒。</summary>
    private const float IgnitionSeconds = 0.30f;

    /// <summary>首领死亡时剑身热光与刃口外焰从当前强度平滑褪尽的时长，单位为秒。</summary>
    private const float ExtinguishSeconds = 1.05f;

    /// <summary>传给 Shader 的点燃进度，0 表示熄灭，1 表示整条剑刃已点燃。</summary>
    private static readonly int IgnitionProperty = Shader.PropertyToID("_Ignition");
    /// <summary>攻击进行时加强贴刃火，起手和收势也读取这个值。</summary>
    private static readonly int AttackHeatProperty = Shader.PropertyToID("_AttackHeat");
    /// <summary>读取已提交的攻击和处决状态。</summary>
    private GreatswordEnemyController enemy;
    /// <summary>从待机火过渡到攻击火的当前强度。</summary>
    private float attackHeat;

    /// <summary>刃根 Y、刃长倒数、刀身中心 X 和全长倒数，供金属材质定位火头和刃口。</summary>
    private static readonly int BladeHeatAxisProperty = Shader.PropertyToID("_BladeHeatAxis");

    /// <summary>贴在两侧刃口的火焰材质，保留旧场景中已经序列化的材质引用。</summary>
    [FormerlySerializedAs("burstMaterial")]
    [SerializeField] private Material bladeFireMaterial;

    /// <summary>随风离开剑身的火星材质。场景省略它时仍可显示刃面热光和外焰。</summary>
    [SerializeField] private Material emberMaterial;

    /// <summary>二阶段实际挥砍时使用的火弧材质。</summary>
    [SerializeField] private Material trailMaterial;

    /// <summary>刃根附近的无阴影暖光，点火时照亮身边的护甲或地面。</summary>
    private Light fireLight;

    /// <summary>记录已点燃大剑刀路的组件。</summary>
    private GreatswordFireTrail trail;

    /// <summary>首次点燃时创建的剑火渲染器，之后只切换显示状态。</summary>
    private MeshRenderer fireRenderer;

    /// <summary>W16 的金属剑身渲染器，包含接收发光遮罩的刃面材质槽。</summary>
    private MeshRenderer bladeRenderer;

    /// <summary>运行时生成的剑火网格，组件销毁时释放。</summary>
    private Mesh fireMesh;

    /// <summary>从刃根至剑身中段发射短寿命火星的粒子系统。</summary>
    private ParticleSystem embers;

    /// <summary>保存这把剑的点燃进度和刃长，供剑身和火焰面片重复使用。</summary>
    private MaterialPropertyBlock ignitionProperties;

    /// <summary>当前点燃进度。到 1 后，火焰由 Shader 持续更新。</summary>
    private float ignition;

    /// <summary>首领死亡后剑火正在平滑渐隐至熄灭时为真。</summary>
    private bool fadingOut;

    /// <summary>首领死亡后大剑刃火与剑身热光是否仍在渐隐褪去中，供死亡消融组件等待火焰先褪尽。</summary>
    public bool IsFadingOut => fadingOut && fireRenderer != null && fireRenderer.enabled && ignition > .001f;

    /// <summary>强化施力时挂上剑火并开始点燃。已完成强化的角色重新启用时直接恢复薄火。</summary>
    public void Ignite(GameObject rightWeaponHandle, bool alreadyLit = false)
    {
        if (!isActiveAndEnabled || bladeFireMaterial == null) return;
        if (fireRenderer == null)
        {
            // 用可见剑身定位。跃劈会临时缩短伤害盒，剑火仍应覆盖整条剑刃。
            Transform sword = rightWeaponHandle.transform.Find("SM_Sword_3/W16 刀身");
            if (sword == null) return;
            CreateFire(sword);
        }

        fadingOut = false;
        ignition = alreadyLit ? 1f : 0f;
        ApplyIgnition();
        fireRenderer.enabled = true;
        if (trail != null) trail.enabled = true;
        if (embers != null) embers.Play(false);
    }

    /// <summary>首领死亡时停止继续喷发新剑刃火星，并让剑身热光、两侧外焰与暖光在倒地过程中平滑褪尽。</summary>
    public void FadeOut()
    {
        if (fireRenderer == null || !fireRenderer.enabled || ignition <= 0f)
        {
            Extinguish();
            return;
        }

        fadingOut = true;
        if (embers != null)
            embers.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    /// <summary>强化中断或停用组件时，立即清除剑身热光、外焰和火星。</summary>
    public void Extinguish()
    {
        fadingOut = false;
        if (fireRenderer == null) return;
        fireRenderer.enabled = false;
        if (trail != null) trail.enabled = false;
        ignition = 0f;
        attackHeat = 0f;
        ApplyIgnition();
        if (bladeRenderer != null) bladeRenderer.SetPropertyBlock(null);
        if (embers != null) embers.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    /// <summary>推进点燃、攻击火势或死亡渐隐熄灭；点火进度越过 42% 时额外发出一颗火星。</summary>
    private void Update()
    {
        if (fireRenderer == null || !fireRenderer.enabled) return;

        float previous = ignition;
        float previousHeat = attackHeat;
        if (fadingOut)
        {
            ignition = Mathf.MoveTowards(previous, 0f, Time.deltaTime / ExtinguishSeconds);
            attackHeat = Mathf.MoveTowards(previousHeat, 0f, Time.deltaTime * 4f);
            ApplyIgnition();
            if (ignition <= 0f)
            {
                fadingOut = false;
                fireRenderer.enabled = false;
                if (trail != null) trail.enabled = false;
                if (bladeRenderer != null) bladeRenderer.SetPropertyBlock(null);
            }
            return;
        }

        ignition = Mathf.MoveTowards(previous, 1f, Time.deltaTime / IgnitionSeconds);
        attackHeat = Mathf.MoveTowards(attackHeat, enemy != null && enemy.ShowsAttackFlame ? 1f : 0f, Time.deltaTime * 10f);
        if (ignition == previous && attackHeat == previousHeat) return;
        ApplyIgnition();
        if (embers != null && previous < .42f && ignition >= .42f) embers.Emit(1);
    }

    /// <summary>把同一个点燃进度写入薄火和金属剑身，使它们同时亮起和熄灭。</summary>
    private void ApplyIgnition()
    {
        ignitionProperties.SetFloat(IgnitionProperty, ignition);
        ignitionProperties.SetFloat(AttackHeatProperty, attackHeat);
        fireRenderer.SetPropertyBlock(ignitionProperties);
        bladeRenderer.SetPropertyBlock(ignitionProperties);
        fireLight.enabled = ignition > 0f;
        fireLight.intensity = ignition * (2.0f + .42f * attackHeat);
    }

    /// <summary>从 W16 的两侧刃面起铺设薄火，火舌沿刃口向外逐渐消失。</summary>
    private void CreateFire(Transform sword)
    {
        enemy = GetComponent<GreatswordEnemyController>();
        Bounds bounds = sword.GetComponent<MeshFilter>().sharedMesh.bounds;
        float swordLength = bounds.size.y;
        // W16 的剑尖在低 Y 端。沿用试装工具在总长 69.5% 处确定的刃根位置。
        Vector3 root = new Vector3(bounds.center.x, bounds.min.y + swordLength * .695f, bounds.center.z);
        Vector3 tip = new Vector3(root.x, bounds.min.y - swordLength * .006f, root.z);
        // 宽度取自 W16 的可见刀刃，单位为整把剑长度的比例。护手比刀刃宽，不能拿来定位火根。
        float[] along = { 0f, .10f, .31f, .48f, .68f, .77f, .88f, .96f, 1f };
        float[] halfWidths = { .031f, .032f, .029f, .0265f, .023f, .020f, .0114f, .0057f, 0f };
        const int stripCount = 6;
        const int pointsPerRow = 3;
        var vertices = new Vector3[stripCount * along.Length * pointsPerRow];
        var uv = new Vector3[vertices.Length];
        var triangles = new int[stripCount * (along.Length - 1) * 12];
        int index = 0;
        for (int strip = 0; strip < stripCount; strip++)
        {
            // 前四条覆盖左右刃口的正反面，最后两条分别朝向左右薄侧。
            bool edgeOn = strip >= 4;
            float side = strip < 2 || strip == 4 ? -1f : 1f;
            float face = strip % 2 == 0 ? 1f : -1f;
            for (int row = 0; row < along.Length; row++)
            {
                int v = (strip * along.Length + row) * pointsPerRow;
                Vector3 center = Vector3.Lerp(root, tip, along[row]);
                float width = halfWidths[row] * swordLength;
                if (edgeOn)
                {
                    // 这一层横跨刀身厚度，根部贴着刃口。两端在厚度方向渐隐，正面仍由原来的火纹主导。
                    vertices[v] = center + new Vector3(side * width * 1.37f, 0f, -width);
                    vertices[v + 1] = center + Vector3.right * (side * width * 1.01f);
                    vertices[v + 2] = center + new Vector3(side * width * 1.29f, 0f, width);
                    uv[v] = new Vector3(side, along[row], 1f);
                    uv[v + 1] = new Vector3(side * 2f, along[row], 1f);
                    uv[v + 2] = new Vector3(side * 3f, along[row], 1f);
                }
                else
                {
                    // 火根压在斜刃面上，第二点落在刃口，最外点只给火舌留活动空间。
                    vertices[v] = center + new Vector3(side * width * .39f, 0f, face * width * .35f);
                    vertices[v + 1] = center + new Vector3(side * width, 0f, face * width * .095f);
                    vertices[v + 2] = center + new Vector3(side * width * 2.12f, 0f, face * width * .24f);
                    uv[v] = new Vector2(side, along[row]);
                    uv[v + 1] = new Vector2(side * 1.32f, along[row]);
                    uv[v + 2] = new Vector2(side * 2f, along[row]);
                }
                if (row + 1 == along.Length) continue;
                for (int column = 0; column < 2; column++)
                {
                    int first = v + column;
                    int across = first + 1;
                    int next = first + pointsPerRow;
                    // 正反两面分别朝外。同一视角只画当前朝向镜头的薄火。
                    bool reverse = edgeOn ? side < 0f : side * face > 0f;
                    triangles[index++] = first;
                    triangles[index++] = reverse ? next : across;
                    triangles[index++] = reverse ? across : next;
                    triangles[index++] = across;
                    triangles[index++] = reverse ? next : next + 1;
                    triangles[index++] = reverse ? next + 1 : next;
                }
            }
        }
        fireMesh = new Mesh { name = "W16 两侧刃火", vertices = vertices, triangles = triangles };
        fireMesh.SetUVs(0, uv);
        var fire = new GameObject("大剑刃火");
        fire.layer = sword.gameObject.layer;
        fire.transform.SetParent(sword, false);
        fire.AddComponent<MeshFilter>().sharedMesh = fireMesh;
        fireRenderer = fire.AddComponent<MeshRenderer>();
        fireRenderer.sharedMaterial = bladeFireMaterial;
        fireRenderer.shadowCastingMode = ShadowCastingMode.Off;
        fireRenderer.receiveShadows = false;
        bladeRenderer = sword.GetComponent<MeshRenderer>();
        ignitionProperties = new MaterialPropertyBlock();
        ignitionProperties.SetVector(BladeHeatAxisProperty, new Vector4(root.y, 1f / (root.y - tip.y), root.x, 1f / swordLength));
        if (emberMaterial != null) CreateEmbers(sword, root, tip, swordLength);
        var glow = new GameObject("大剑火光");
        glow.transform.SetParent(sword, false);
        glow.transform.localPosition = Vector3.Lerp(root, tip, .38f);
        fireLight = glow.AddComponent<Light>();
        fireLight.type = LightType.Point;
        fireLight.color = new Color(1f, .32f, .085f);
        fireLight.range = 1.8f;
        fireLight.shadows = LightShadows.None;
        if (trailMaterial != null && sword.parent.TryGetComponent(out BoxCollider window))
        {
            var path = new GameObject("大剑挥砍火弧");
            path.layer = sword.gameObject.layer;
            path.transform.SetParent(sword, false);
            trail = path.AddComponent<GreatswordFireTrail>();
            trail.Configure(root, tip, window, trailMaterial, embers);
        }
    }

    /// <summary>在刃根与剑身中段布置发射范围。火星出生后在世界空间里飘散。</summary>
    private void CreateEmbers(Transform sword, Vector3 root, Vector3 tip, float swordLength)
    {
        var emitter = new GameObject("大剑火星");
        emitter.layer = sword.gameObject.layer;
        emitter.transform.SetParent(sword, false);
        emitter.transform.localPosition = Vector3.Lerp(root, tip, .38f);
        embers = emitter.AddComponent<ParticleSystem>();
        embers.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = embers.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 8;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.21f, .39f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.12f, .30f);
        // 面片外圈是很淡的红灰，真正发亮的火星只占中心的一小点。
        main.startSize = new ParticleSystem.MinMaxCurve(.023f, .055f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .22f, .06f, .68f), new Color(1f, .59f, .17f));
        main.gravityModifier = -.065f;

        var shape = embers.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .5f;
        shape.scale = new Vector3(swordLength * .065f, (root.y - tip.y) * .54f, swordLength * .057f);

        var emission = embers.emission;
        emission.rateOverTime = 2.4f;
        var color = embers.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        // 寿命后半段逐渐转暗红，再淡到透明。
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(.65f, .28f, .17f), 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.72f, .16f), new GradientAlphaKey(.36f, .54f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var renderer = emitter.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = emberMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.lengthScale = 1.25f;
        renderer.velocityScale = .08f;
        renderer.cameraVelocityScale = 0f;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    /// <summary>转告刀路组件本次动作是否为跃劈。首次点燃前无需处理。</summary>
    public void SetDiving(bool value) => trail?.SetDiving(value);

    /// <summary>二阶段下劈二开始挥剑时，让火弧先记录刀路，伤害按稍后的动画事件开启。</summary>
    public void BeginDiveTrail() => trail?.BeginDiveTrail();

    /// <summary>收到实际落脚点时播放踏地爆火。</summary>
    internal void PlayStompImpact(RaycastHit hit) => trail?.PlayStompImpact(hit);

    /// <summary>二阶段每次通过开窗检查时，按招式编号和动画内时间设置这一刀的火焰。</summary>
    public void BeginSwing(int slot, float clipTime) => trail?.BeginSwing(slot, clipTime);

    /// <summary>单独停用特效组件时清除剑上的全部火焰效果。</summary>
    private void OnDisable() => Extinguish();

    /// <summary>组件销毁时清理创建的火焰、火星对象和运行时网格。</summary>
    private void OnDestroy()
    {
        if (fireRenderer != null) Destroy(fireRenderer.gameObject);
        if (embers != null) Destroy(embers.gameObject);
        if (trail != null) Destroy(trail.gameObject);
        if (fireLight != null) Destroy(fireLight.gameObject);
        if (fireMesh != null) Destroy(fireMesh);
    }
}
