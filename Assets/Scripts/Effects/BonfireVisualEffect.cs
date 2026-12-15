using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>驱动单座篝火在未点燃与已点燃两种状态之间的多层火焰网格、上升火星粒子、暖橙摇曳点光源以及炭木与螺旋残剑的自发光变化。</summary>
public sealed class BonfireVisualEffect : MonoBehaviour
{
    /// <summary>首次点燃篝火时火焰与光芒从零升到满值的过渡秒数。</summary>
    private const float IgniteTransitionDuration = 0.65f;

    /// <summary>环绕螺旋残剑生成的交叉火焰面片数量，保证玩家从任意水平角度观察都有饱满火冠。</summary>
    private const int FlameSheetCount = 8;

    /// <summary>篝火火焰材质中控制点燃进度的着色器属性编号。</summary>
    private static readonly int IgniteProgressProperty = Shader.PropertyToID("_IgniteProgress");

    /// <summary>篝火火焰材质中传入不受游戏暂停影响时间的着色器属性编号。</summary>
    private static readonly int FlameTimeProperty = Shader.PropertyToID("_FlameTime");

    /// <summary>通用渲染管线标准材质中控制自发光颜色的着色器属性编号。</summary>
    private static readonly int EmissionColorProperty = Shader.PropertyToID("_EmissionColor");

    /// <summary>篝火灰烬与焦炭木柴的网格渲染器，用于切换未点燃微弱余温与已点燃炽热炭火。</summary>
    [Header("篝火模型与特效引用")]
    public MeshRenderer ashAndLogsRenderer;

    /// <summary>斜插在灰烬中心的螺旋锻铁残剑网格渲染器，点燃后剑身根部发出熔金红光。</summary>
    public MeshRenderer coiledSwordRenderer;

    /// <summary>使用DarkSouls/Effects/BonfireFlame着色器的共享火焰模板材质。</summary>
    public Material flameTemplateMaterial;

    /// <summary>使用DarkSouls/Effects/EmberParticle着色器的共享火星图集材质。</summary>
    public Material emberSparkMaterial;

    /// <summary>当前这座篝火是否处于已点燃状态。</summary>
    public bool IsLit { get; private set; }

    /// <summary>当前从0到1平滑过渡的点燃表现进度。</summary>
    private float _currentIgniteProgress;

    /// <summary>运行时为本座篝火生成的交叉火舌网格对象，销毁时主动释放。</summary>
    private Mesh _flameMesh;

    /// <summary>运行时为本座篝火复制的独立火焰材质实例，销毁时主动释放。</summary>
    private Material _flameMaterialInstance;

    /// <summary>承载交叉火焰网格的渲染器组件。</summary>
    private MeshRenderer _flameRenderer;

    /// <summary>持续向上飘散火星与炭屑的原生粒子系统。</summary>
    private ParticleSystem _emberParticles;

    /// <summary>照亮篝火围石与周围墓园地砖的暖橙色点光源。</summary>
    private Light _fireLight;

    /// <summary>更新灰烬与炭木自发光强度时复用的材质属性块，避免产生额外材质副本。</summary>
    private MaterialPropertyBlock _ashPropertyBlock;

    /// <summary>更新螺旋残剑根部灼烧自发光强度时复用的材质属性块。</summary>
    private MaterialPropertyBlock _swordPropertyBlock;

    /// <summary>每座篝火根据自身世界坐标生成的摇曳相位偏移，避免多座篝火同步闪烁。</summary>
    private float _flickerSeed;

    /// <summary>初始化篝火的交叉火焰网格、火星粒子、点光源与材质属性块，并应用当前点燃状态。</summary>
    private void Awake()
    {
        _ashPropertyBlock = new MaterialPropertyBlock();
        _swordPropertyBlock = new MaterialPropertyBlock();
        Vector3 pos = transform.position;
        _flickerSeed = Mathf.Abs(pos.x * 0.73f + pos.z * 1.19f) % 37f;

        AutoResolveModelRenderers();
        BuildFlameCrownMesh();
        BuildEmberParticles();
        BuildFirePointLight();
        ApplyVisualProgress(_currentIgniteProgress);
    }

    /// <summary>在未手动拖拽子渲染器引用时，按Blender导出的固定子节点名称自动绑定灰烬炭木与螺旋残剑渲染器。</summary>
    private void AutoResolveModelRenderers()
    {
        if (ashAndLogsRenderer != null && coiledSwordRenderer != null) return;

        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            MeshRenderer candidate = renderers[i];
            if (candidate == null) continue;
            if (ashAndLogsRenderer == null && candidate.name.Contains("AshAndLogs"))
                ashAndLogsRenderer = candidate;
            else if (coiledSwordRenderer == null && candidate.name.Contains("CoiledSword"))
                coiledSwordRenderer = candidate;
        }
    }

    /// <summary>读取存档恢复场景或首次点燃篝火时调用；immediate为true时直接切换到目标状态，为false时播放窜火与迸发火星过渡。</summary>
    public void SetLitState(bool lit, bool immediate)
    {
        bool newlyIgnited = lit && !IsLit && !immediate;
        IsLit = lit;

        if (immediate)
        {
            _currentIgniteProgress = lit ? 1f : 0f;
            ApplyVisualProgress(_currentIgniteProgress);
        }

        UpdateParticleEmissionState(newlyIgnited);
    }

    /// <summary>每帧使用不受Time.timeScale影响的时间推进火焰翻腾、点燃过渡与暖橙点光源摇曳，确保打开篝火菜单暂停世界时火焰依然自然跳动。</summary>
    private void Update()
    {
        float target = IsLit ? 1f : 0f;
        if (!Mathf.Approximately(_currentIgniteProgress, target))
        {
            float step = Time.unscaledDeltaTime / IgniteTransitionDuration;
            _currentIgniteProgress = Mathf.MoveTowards(_currentIgniteProgress, target, step);
        }

        ApplyVisualProgress(_currentIgniteProgress);
    }

    /// <summary>把当前点燃进度与实时波动写入火焰材质、点光源以及炭木和残剑的自发光属性块。</summary>
    private void ApplyVisualProgress(float progress)
    {
        float now = Time.unscaledTime + _flickerSeed;
        float noiseA = Mathf.PerlinNoise(now * 3.8f, _flickerSeed);
        float noiseB = Mathf.PerlinNoise(_flickerSeed, now * 7.6f);
        float flicker = 0.86f + 0.18f * noiseA + 0.10f * (noiseB - 0.5f);

        if (_flameMaterialInstance != null)
        {
            _flameMaterialInstance.SetFloat(IgniteProgressProperty, progress);
            _flameMaterialInstance.SetFloat(FlameTimeProperty, now);
            if (_flameRenderer != null)
                _flameRenderer.enabled = progress > 0.002f;
        }

        if (_fireLight != null)
        {
            // 未点燃时保留极微弱的炭火暗红余温点光，点燃后扩展为照亮整圈石板与角色的暖金橙火光。
            float unlitIntensity = 0.22f * (0.9f + 0.2f * noiseA);
            float litIntensity = 3.15f * flicker;
            _fireLight.intensity = Mathf.Lerp(unlitIntensity, litIntensity, progress);
            _fireLight.range = Mathf.Lerp(1.65f, 6.2f, progress);
            _fireLight.color = Color.Lerp(new Color(0.92f, 0.26f, 0.08f), new Color(1.0f, 0.56f, 0.20f), progress);
        }

        if (ashAndLogsRenderer != null)
        {
            ashAndLogsRenderer.GetPropertyBlock(_ashPropertyBlock);
            float ashGlow = Mathf.Lerp(0.24f, 2.05f * flicker, progress);
            _ashPropertyBlock.SetColor(EmissionColorProperty, new Color(1.0f, 0.58f, 0.22f, 1f) * ashGlow);
            ashAndLogsRenderer.SetPropertyBlock(_ashPropertyBlock);
        }

        if (coiledSwordRenderer != null)
        {
            coiledSwordRenderer.GetPropertyBlock(_swordPropertyBlock);
            float swordGlow = Mathf.Lerp(0.0f, 1.75f * (0.92f + 0.12f * noiseA), progress);
            _swordPropertyBlock.SetColor(EmissionColorProperty, new Color(1.0f, 0.48f, 0.14f, 1f) * swordGlow);
            coiledSwordRenderer.SetPropertyBlock(_swordPropertyBlock);
        }
    }

    /// <summary>在灰烬堆上方构建围绕螺旋残剑交错排布的八片锥形火舌网格，使任意镜头方向均能看到立体火舌。</summary>
    private void BuildFlameCrownMesh()
    {
        Shader shader = flameTemplateMaterial != null
            ? flameTemplateMaterial.shader
            : Shader.Find("DarkSouls/Effects/BonfireFlame");
        if (shader == null) return;

        GameObject flameObj = new GameObject("BonfireFlameCrown");
        flameObj.transform.SetParent(transform, false);
        flameObj.transform.localPosition = new Vector3(0f, 0.12f, 0f);

        _flameMesh = new Mesh { name = "BonfireCrossedFlameCrown" };
        var vertices = new Vector3[FlameSheetCount * 4];
        var uvs = new Vector2[vertices.Length];
        var sheetInfos = new List<Vector2>(vertices.Length);
        var triangles = new int[FlameSheetCount * 6];

        for (int i = 0; i < FlameSheetCount; i++)
        {
            float angle = (i / (float)FlameSheetCount) * Mathf.PI;
            bool innerTall = (i % 2) == 0;
            float halfW = innerTall ? 0.26f : 0.35f;
            float topY = innerTall ? 0.86f : 0.62f;
            float lean = innerTall ? 0.03f : 0.07f;

            Vector3 right = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * halfW;
            Vector3 normalOffset = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * ((i - 3.5f) * 0.008f);
            Vector3 topShift = new Vector3(-0.02f, topY, 0f) + normalOffset * (1f + lean);

            int vBase = i * 4;
            vertices[vBase + 0] = -right + normalOffset;
            vertices[vBase + 1] = right + normalOffset;
            vertices[vBase + 2] = -right * 0.72f + topShift;
            vertices[vBase + 3] = right * 0.72f + topShift;

            uvs[vBase + 0] = new Vector2(0f, 0f);
            uvs[vBase + 1] = new Vector2(1f, 0f);
            uvs[vBase + 2] = new Vector2(0f, 1f);
            uvs[vBase + 3] = new Vector2(1f, 1f);

            Vector2 info = new Vector2(i / (float)FlameSheetCount, innerTall ? 0.88f : 1.08f);
            sheetInfos.Add(info);
            sheetInfos.Add(info);
            sheetInfos.Add(info);
            sheetInfos.Add(info);

            int tBase = i * 6;
            triangles[tBase + 0] = vBase + 0;
            triangles[tBase + 1] = vBase + 2;
            triangles[tBase + 2] = vBase + 1;
            triangles[tBase + 3] = vBase + 1;
            triangles[tBase + 4] = vBase + 2;
            triangles[tBase + 5] = vBase + 3;
        }

        _flameMesh.vertices = vertices;
        _flameMesh.uv = uvs;
        _flameMesh.SetUVs(1, sheetInfos);
        _flameMesh.triangles = triangles;
        _flameMesh.bounds = new Bounds(new Vector3(0f, 0.45f, 0f), new Vector3(1.4f, 1.4f, 1.4f));

        MeshFilter filter = flameObj.AddComponent<MeshFilter>();
        filter.sharedMesh = _flameMesh;

        _flameRenderer = flameObj.AddComponent<MeshRenderer>();
        _flameRenderer.shadowCastingMode = ShadowCastingMode.Off;
        _flameRenderer.receiveShadows = false;
        _flameMaterialInstance = flameTemplateMaterial != null
            ? new Material(flameTemplateMaterial)
            : new Material(shader);
        _flameRenderer.sharedMaterial = _flameMaterialInstance;
    }

    /// <summary>创建沿螺旋残剑缓慢盘旋上升的火星与余烬粒子系统，复用项目已有的EmberParticle材质。</summary>
    private void BuildEmberParticles()
    {
        GameObject sparkObj = new GameObject("BonfireEmberSparks");
        sparkObj.transform.SetParent(transform, false);
        sparkObj.transform.localPosition = new Vector3(0f, 0.20f, 0f);

        _emberParticles = sparkObj.AddComponent<ParticleSystem>();
        _emberParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = _emberParticles.main;
        main.loop = true;
        main.playOnAwake = false;
        // 开启不受timeScale影响，玩家打开篝火菜单暂停世界时火星仍继续袅袅上升。
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 96;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.15f, 2.35f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.32f, 0.88f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.085f);
        main.gravityModifier = -0.08f;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(1.0f, 0.52f, 0.14f, 1f),
            new Color(1.0f, 0.84f, 0.36f, 1f));

        ParticleSystem.EmissionModule emission = _emberParticles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        ParticleSystem.ShapeModule shape = _emberParticles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 14f;
        shape.radius = 0.22f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        ParticleSystem.ColorOverLifetimeModule col = _emberParticles.colorOverLifetime;
        col.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1.0f, 0.86f, 0.42f), 0.0f),
                new GradientColorKey(new Color(1.0f, 0.46f, 0.12f), 0.55f),
                new GradientColorKey(new Color(0.45f, 0.12f, 0.04f), 1.0f)
            },
            new[]
            {
                new GradientAlphaKey(0.0f, 0.0f),
                new GradientAlphaKey(1.0f, 0.12f),
                new GradientAlphaKey(0.85f, 0.68f),
                new GradientAlphaKey(0.0f, 1.0f)
            });
        col.color = new ParticleSystem.MinMaxGradient(gradient);

        ParticleSystem.SizeOverLifetimeModule sizeOverLife = _emberParticles.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 0.22f));

        ParticleSystem.NoiseModule noise = _emberParticles.noise;
        noise.enabled = true;
        noise.strength = 0.24f;
        noise.frequency = 0.85f;
        noise.scrollSpeed = 0.45f;

        ParticleSystemRenderer renderer = sparkObj.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        Material sparkMat = emberSparkMaterial != null
            ? emberSparkMaterial
            : Resources.Load<Material>("Effects/BossDissolveSpark");
        if (sparkMat != null)
        {
            renderer.sharedMaterial = sparkMat;
            ParticleSystem.TextureSheetAnimationModule sheet = _emberParticles.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 2;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 3.99f);
        }
    }

    /// <summary>根据当前是否已点燃调整持续火星发射速率；首次点燃瞬间额外迸发一簇上升金红火星。</summary>
    private void UpdateParticleEmissionState(bool playIgnitionBurst)
    {
        if (_emberParticles == null) return;

        ParticleSystem.EmissionModule emission = _emberParticles.emission;
        emission.rateOverTime = IsLit ? 18f : 0f;

        if (IsLit)
        {
            if (!_emberParticles.isPlaying)
                _emberParticles.Play();
            if (playIgnitionBurst)
                _emberParticles.Emit(30);
        }
        else if (_emberParticles.isPlaying)
        {
            _emberParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }
    }

    /// <summary>在火焰上方创建照亮石圈、残剑和附近角色的暖橙色动态点光源。</summary>
    private void BuildFirePointLight()
    {
        GameObject lightObj = new GameObject("BonfireWarmLight");
        lightObj.transform.SetParent(transform, false);
        lightObj.transform.localPosition = new Vector3(0f, 0.58f, 0f);

        _fireLight = lightObj.AddComponent<Light>();
        _fireLight.type = LightType.Point;
        _fireLight.shadows = LightShadows.None;
        _fireLight.color = new Color(1.0f, 0.56f, 0.20f);
        _fireLight.range = 1.65f;
        _fireLight.intensity = 0.22f;
    }

    /// <summary>篝火销毁时主动释放运行时创建的火焰网格与独立火焰材质实例。</summary>
    private void OnDestroy()
    {
        if (_flameMaterialInstance != null)
            Destroy(_flameMaterialInstance);
        if (_flameMesh != null)
            Destroy(_flameMesh);
    }
}
