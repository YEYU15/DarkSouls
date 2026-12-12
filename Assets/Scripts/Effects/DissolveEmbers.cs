using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// 整体流程：CPU端自己计算候选点，并通过Emit直接发射。
//
// 目标：火星只从"正在烧的那条边"冒出，位置和画面上消融的边缘对齐。
//
// Awake（准备）：
//   创建粒子系统 → 关闭自动发射和Shape（出生点改由本脚本算）
//   → ConfigureAppearance配置外观 → ConfigureMotion配置漂移
//   → 缓存三角形索引/UV（不随动画变，只读一次）→ 准备一块空Mesh
// OnEnable → Play()让系统跑起来但此刻不冒粒子
//
// LateUpdate（每帧，动画更新后执行）：
//   读消融进度，没开始/已烧完 → 不生成
//   → 按时间累积"尝试次数"（默认640次/秒，乘deltaTime保证帧率无关）
//   → BakeMesh把当前骨骼姿势烘成网格，读出顶点和法线
//   → 从材质读噪声图/平铺/偏移/阈值/边缘宽度
//   → 循环attempts次，每次调TryEmitSample摸一个候选点
//
// TryEmitSample（摸一个点）：
//   随机选三角形 → 三角形内随机取重心坐标(u,v,w)
//   → 同一组权重插值出UV → 复现TRANSFORM_TEX查噪声、减阈值得distance
//   → distance不在[0,_EdgeWidth) → 丢弃
//   → 在范围内 → 插值出位置/法线，转世界空间，particles.Emit()手动发射一颗
//
// 关键：噪声图、UV变换、阈值必须和Shader完全一致，两边算出的边缘才重合，
//       火星位置才能和画面上的消融边界对齐。
//       用LateUpdate是为了在动画更新后读姿势；applyShapeToPosition=false是
//       因为位置已算好，不能让Shape再改一遍。
/// <summary>在mesh1蒙皮表面取候选点，只有噪声值落在余烬窄带内时才生成火星，并配置炭屑外观与漂移。</summary>
public class DissolveEmbers : MonoBehaviour
{
    /// <summary>提供身体和装备共用的消融进度及启用状态。</summary>
    [SerializeField]
    private CharacterDissolve dissolveGroup = null;

    /// <summary>作为取样来源的mesh1蒙皮渲染器，使用它的当前形状和实际材质。</summary>
    [SerializeField]
    private SkinnedMeshRenderer sourceMesh = null;

    /// <summary>分配给粒子渲染器的正式火星材质，粒子颜色通过顶点数据传给这个材质的Shader。</summary>
    [SerializeField]
    private Material sparkMaterial = null;

    /// <summary>出生面片的尺寸范围；图集留白和寿命收缩还会减小实际可见炭屑。</summary>
    [SerializeField]
    private Vector2 startSizeRange = new Vector2(0.07f, 0.17f);

    /// <summary>每秒尝试的候选点数量；只有通过余烬窄带筛选的点才生成火星。</summary>
    [SerializeField, Min(1f)]
    private float candidateSamplesPerSecond = 640f;

    /// <summary>Awake创建的原生粒子系统，只有TryEmitSample决定每颗粒子的出生位置。</summary>
    private ParticleSystem particles;

    /// <summary>为火星设置轻微速度拉伸、透明排序和材质。</summary>
    private ParticleSystemRenderer particleRenderer;

    /// <summary>接收当前蒙皮姿势的临时网格，退出场景时释放。</summary>
    private Mesh bakedMesh;

    /// <summary>mesh1的三角形顶点索引，启动时读取一次。</summary>
    private int[] triangles;

    /// <summary>mesh1的第一组UV，与身体Shader的TEXCOORD0对应。</summary>
    private Vector2[] uvs;

    /// <summary>复用列表接收当前姿势的顶点位置，坐标相对sourceMesh。</summary>
    private readonly List<Vector3> vertices = new List<Vector3>();

    /// <summary>复用列表接收当前姿势的顶点法线，用于向表面外偏移和散开。</summary>
    private readonly List<Vector3> normals = new List<Vector3>();

    /// <summary>保留不足一次的候选取样次数，让每秒尝试数量不依赖帧率。</summary>
    private float remainingAttempts = 0f;

    /// <summary>Unity调用Awake创建粒子系统，再直接调用两个配置方法；不依赖其他脚本覆盖参数的执行顺序。</summary>
    private void Awake()
    {
        // 添加粒子系统时，Unity也会创建它的粒子渲染器。
        particles = gameObject.AddComponent<ParticleSystem>();
        // AddComponent会开始模拟，先Stop并清空，等所有配置完成后再Play。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particleRenderer = GetComponent<ParticleSystemRenderer>();
        // 配外观：只改粒子长什么样，不碰出生位置。
        ConfigureAppearance();
        ConfigureMotion();

        // 关掉原生发射：不再按rateOverTime自动冒，改由本脚本手动Emit。
        var emission = particles.emission;
        emission.enabled = false;
        // 关掉Shape：本脚本自己算出生位置，不需要Shape再加工。
        var shape = particles.shape;
        shape.enabled = false;

        // 准备一块空Mesh，之后每帧把当前骨骼姿势烘进来（顶点位置会变）。
        bakedMesh = new Mesh();
        bakedMesh.name = "Runtime Dissolve Skinned Mesh";

        // 缓存网格拓扑和UV：开启读写的网格直接读取，未开启读写的网格先烘焙一次提取拓扑与UV。
        if (sourceMesh.sharedMesh.isReadable)
        {
            triangles = sourceMesh.sharedMesh.triangles;
            uvs = sourceMesh.sharedMesh.uv;
        }
        else
        {
            sourceMesh.BakeMesh(bakedMesh, false);
            triangles = bakedMesh.triangles;
            uvs = bakedMesh.uv;
        }

        // 按顶点数一次性预分配位置与法线缓冲区，避免消融首帧 LateUpdate 反复扩容造成 80+ KB 托管内存尖峰。
        int vertexCount = uvs != null ? uvs.Length : 0;
        if (vertexCount > 0)
        {
            vertices.Capacity = vertexCount;
            normals.Capacity = vertexCount;
        }
    }

    /// <summary>供首领死亡消融在激活余烬子节点前绑定消融进度源、取样蒙皮网格、火星材质与每秒取样次数。</summary>
    public void Configure(CharacterDissolve group, SkinnedMeshRenderer mesh, Material sparkMat, float samplesPerSecond = 640f)
    {
        dissolveGroup = group;
        sourceMesh = mesh;
        sparkMaterial = sparkMat;
        candidateSamplesPerSecond = samplesPerSecond;
    }

    /// <summary>Awake调用本方法，修改出生差异、寿命变化与图集UV；不参与边缘筛选。</summary>
    private void ConfigureAppearance()
    {
        // 主模块——火星整体的"物理规则"。
        var main = particles.main;
        // 一个循环的时长，配合loop无限重复；出生由TryEmitSample控制。
        main.duration = 5f;
        main.loop = true;
        main.playOnAwake = false;
        // World表示粒子发射后不跟着节点走，火星会留在世界空间中继续飘。
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // 出生初速度由TryEmitSample的EmitParams.velocity提供。
        main.startSpeed = 0f;

        // 寿命拉长到0.65~1.8秒：炭屑要飘一会儿，不是一闪就没。
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.8f);

        // 图集每格有透明留白，实际炭屑比整个粒子面片小。
        main.startSize = new ParticleSystem.MinMaxCurve(startSizeRange.x, startSizeRange.y);

        // 增加可同时存活的粒子上限，避免提高取样频率后仍被原来的80颗限制。
        main.maxParticles = 240;

        // 出生旋转随机0~2π：每片炭屑朝向不同，不整齐。
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        // 重力倍率很小（-0.004）：只增加少量上浮，运动主要来自初速度、上升速度和Noise。
        main.gravityModifier = -0.004f;

        // 出生色渐变——注意时间轴不是"寿命"，而是"随机取色的分布区间"。
        // 渐变上哪段越长，落在那段的粒子就越多：0~0.85 段长，所以 85% 粒子偏暗；
        // 0.85~1 段短，只有 15% 粒子出生时是亮黄，像刚崩出的热炭。
        var birthColors = new Gradient();
        birthColors.SetKeys(
            new[]
            {
                // 0~0.85：暗棕到中棕，占85%的取样概率。
                new GradientColorKey(new Color(0.4f, 0.22f, 0.08f), 0f),
                new GradientColorKey(new Color(0.65f, 0.4f, 0.15f), 0.85f),
                // 0.85~1：亮黄，占15%的取样概率，少数粒子出生更亮。
                new GradientColorKey(new Color(1f, 0.9f, 0.6f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });

        // RandomColor模式：每颗粒子出生时在渐变上随机取一个位置，不是所有粒子同一个出生色。
        main.startColor = new ParticleSystem.MinMaxGradient(birthColors)
        {
            mode = ParticleSystemGradientMode.RandomColor
        };

        // 冷却渐变：时间轴是寿命（0出生→1死亡），所有粒子共用同一条。
        // 注意：startColor 和 colorOverLifetime 不是二选一，引擎内部会自动"相乘"，
        //       最终顶点颜色 = 出生色 × 寿命色。代码里没有这行乘法，它在粒子系统内部完成。
        var cooling = new Gradient();
        cooling.SetKeys(
            new[]
            {
                // 寿命0：白色（最热）。
                new GradientColorKey(Color.white, 0f),
                new GradientColorKey(new Color(1f, 0.55f, 0.18f), 0.25f),
                new GradientColorKey(new Color(0.65f, 0.15f, 0.025f), 0.65f),
                // 寿命1：几乎全黑（凉透）。
                new GradientColorKey(new Color(0.08f, 0.015f, 0.005f), 1f)
            },
            new[]
            {
                // 出生alpha为0、4%处到1：避免出生瞬间"啪"一下出现，先透明再快速变实。
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(1f, 0.04f),
                new GradientAlphaKey(0.9f, 0.55f),
                // 寿命末尾淡出到0，不是突然消失。
                new GradientAlphaKey(0f, 1f)
            });
        var color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(cooling);

        // 尺寸随寿命变化——曲线值乘到出生尺寸上，所以1=原尺寸，0=消失。
        // 曲线先慢后快：0%~40%只缩到85%，之后加速缩小，100%缩到0。
        var size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            // 寿命0%：100%（原尺寸）
            // 寿命40%：85%（前段缓慢缩小）
            // 寿命80%：40%（后段加速缩小）
            // 寿命100%：0（完全消失）
            new Keyframe(0f, 1f), new Keyframe(0.4f, 0.85f),
            new Keyframe(0.8f, 0.4f), new Keyframe(1f, 0f)));

        // 旋转随寿命变化：每颗粒子以-0.6~0.6弧度/秒缓慢自转。
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.z = new ParticleSystem.MinMaxCurve(-0.6f, 0.6f);

        // 每颗粒子从2×2图集中随机选一格；Frame over Time为0，寿命期间不切换形状。
        var sheet = particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.timeMode = ParticleSystemAnimationTimeMode.Lifetime;
        // startFrame随机0~4：每颗粒子出生时随机挑一格，形状不一样。
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);
        // frameOverTime = 0：寿命期间不换帧，形状固定。
        sheet.frameOverTime = 0f;
        sheet.uvChannelMask = UVChannelFlags.UV0;

        // 短距离速度拉伸由原生Renderer生成面片，不需要自定义拖尾。
        particleRenderer.renderMode = ParticleSystemRenderMode.Stretch;

        // 相机速度不参与拉伸（0）：只按粒子自身速度拉伸，避免镜头一动就拉长。
        particleRenderer.cameraVelocityScale = 0f;

        // 按粒子速度轻微拉伸（0.035）：快速移动的炭屑略长，慢的接近方形。
        particleRenderer.velocityScale = 0.035f;

        // 拉伸长度倍率1：不改拉伸后的长度。
        particleRenderer.lengthScale = 1f;

        // 自由拉伸：拉伸方向跟随速度方向，不是固定轴。
        particleRenderer.freeformStretching = true;

        // 不随拉伸方向旋转：保持面片自身朝向，避免形状扭曲。
        particleRenderer.rotateWithStretchDirection = false;

        // 按到相机的距离排序：透明粒子正确的叠加顺序。
        particleRenderer.sortMode = ParticleSystemSortMode.Distance;
    
        // 挂上火星材质，粒子用其中的EmberParticle Shader来画；sharedMaterial不复制实例。
        particleRenderer.sharedMaterial = sparkMaterial;

        // 只传 Shader 需要的位置、颜色、UV；这三项必须和 EmberParticle 的 Attributes 一一对应，
        // 少传 Position 粒子堆原点、少传 Color 全黑、少传 UV 全透明。
        particleRenderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        });

        // 火星是发光微粒，不投影也不接收阴影；Shader 里没有光照计算，关了省性能。
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;

    }

    /// <summary>Awake在外观配置完成后调用本方法，设置额外上升速度与原生Noise。</summary>
    private void ConfigureMotion()
    {
        // 额外的运动速度使用三轴小幅随机值。
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;

        // x/z方向±0.06小幅随机：炭屑左右前后轻微飘。
        velocity.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

        // y方向0.12~0.35随机：仍然向上，但每颗速度不同，不整齐。
        velocity.y = new ParticleSystem.MinMaxCurve(0.12f, 0.35f);

        velocity.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

        // 启用原生Noise：在规则速度之上再叠一层"不规则气流"，让炭屑飘得不那么直。
        var noise = particles.noise;
        noise.enabled = true;

        // 三轴分开设强度：横向(X/Z)扰动大，纵向(Y)小。
        // Y方向已经有"往上飘"的速度，噪声再大幅上下推会乱，所以Y只给一点点。
        noise.separateAxes = true;
        noise.strengthX = 0.12f;
        noise.strengthY = 0.04f;
        noise.strengthZ = 0.12f;

        // 频率低 → 噪声变化平缓 → 缓慢漂移；调高会变成原地抖动。
        noise.frequency = 0.6f;

        // 噪声场本身缓慢滚动，同一位置的扰动随时间变，漂移方向不会一直固定。
        noise.scrollSpeed = 0.15f;

        // 开启后，噪声强度会随频率提高按比例降低；它不是按寿命衰减。
        noise.damping = true;

        // 只1层噪声、低质量采样：够看、省性能，炭屑这种小东西不需要多层细节。
        noise.octaveCount = 1;
        noise.quality = ParticleSystemNoiseQuality.Low;

        // 噪声只推动位置，不改旋转和大小（旋转归rotationOverLifetime、大小归sizeOverLifetime管）。
        noise.positionAmount = 1f;
        noise.rotationAmount = 0f;
        noise.sizeAmount = 0f;
    }

    /// <summary>系统跑起来（模拟、颜色渐变、速度生效），但发射和Shape都关着，此刻不冒粒子。</summary>
    private void OnEnable()
    {
        particles.Play();
    }

    /// <summary>LateUpdate在本帧动画更新后读取姿势，随后调用TryEmitSample筛选候选点。</summary>
    private void LateUpdate()
    {
        // 读当前消融进度。
        float amount = dissolveGroup.DissolveAmount;

        // 没开始烧、已烧完、或组件没启用 → 不生成，清空累积的尝试次数。
        if (!dissolveGroup.isActiveAndEnabled || amount <= 0f || amount >= 1f)
        {
            remainingAttempts = 0f;
            return;
        }

        // 算这一帧该"摸"几次：当前每秒候选次数 × 这一帧过了多少秒。
        // 乘dt是为了让每秒尝试量不随帧率变——60帧和30帧，每秒摸的次数一样。
        remainingAttempts += candidateSamplesPerSecond * Time.deltaTime;

        // 只摸整数次（不能摸半次）；小数部分留下，下一帧继续累积，不丢。
        int attempts = Mathf.FloorToInt(remainingAttempts);
        remainingAttempts -= attempts;
        if (attempts == 0)
            return;

        // 把当前这一帧骨骼动画作用后的皮肤形状烘成静态网格，才能读到顶点在哪。
        // false表示不预先乘缩放，后面统一TransformPoint转世界空间。
        sourceMesh.BakeMesh(bakedMesh, false);

        // 读出这一帧变形后的顶点位置和法线（局部空间）。
        bakedMesh.GetVertices(vertices);
        bakedMesh.GetNormals(normals);

        // 从材质读噪声图和UV变换，保证和Shader用同一张图、同一套平铺/偏移。
        Material material = sourceMesh.sharedMaterial;
        var noise = (Texture2D)material.GetTexture("_NoiseMap");
        Vector2 scale = material.GetTextureScale("_NoiseMap");
        Vector2 offset = material.GetTextureOffset("_NoiseMap");

        // 和Shader完全相同的阈值映射，保证边缘位置两边算出来一致。
        float threshold = Mathf.Lerp(-0.01f, 1.01f, amount);

        // 边缘宽度，决定窄带有多宽。
        float width = material.GetFloat("_EdgeWidth");

        // 摸 attempts 次，每次摸一个点、判断在不在边缘窄带，在就Emit一颗。
        for (int i = 0; i < attempts; i++)
            TryEmitSample(noise, scale, offset, threshold, width);
    }

    /// <summary>用同一组权重插值候选点的位置、法线与UV，再用Shader相同的距离条件决定是否Emit。</summary>
    private void TryEmitSample(Texture2D noise, Vector2 scale, Vector2 offset, float threshold, float width)
    {
        // ponytail: 当前等概率选择三角形，细分更密的区域可能更密集；需要均匀面积密度时再按三角形面积加权。
        int triangle = Random.Range(0, triangles.Length / 3) * 3;

        // 取出这个三角形的三个顶点索引。
        int a = triangles[triangle];
        int b = triangles[triangle + 1];
        int c = triangles[triangle + 2];

        // 在三角形内随机取重心坐标：u,v 随机，u+v>1 时翻转，保证点落在三角形内。
        float u = Random.value;
        float v = Random.value;
        if (u + v > 1f)
        {
            u = 1f - u;
            v = 1f - v;
        }

        // 第三个权重 w 由1减去另外两个得到，三个权重和为1。
        float w = 1f - u - v;

        // 用同一组权重插值UV：三个顶点UV加权，得到候选点的UV。
        Vector2 uv = uvs[a] * w + uvs[b] * u + uvs[c] * v;

        // 复现 TRANSFORM_TEX：uv 乘平铺加偏移，和Shader查噪声的位置一致。
        Vector2 noiseUV = Vector2.Scale(uv, scale) + offset;

        // 查噪声值，减阈值得到距离：>=0 还没烧掉，<0 已烧掉。
        float distance = noise.GetPixelBilinear(noiseUV.x, noiseUV.y).r - threshold;

        // 只保留落在 [0, width) 的候选点：不在消融边缘窄带内的直接丢弃。
        if (distance < 0f || distance >= width)
            return;

        // 同一组权重插值位置和法线，得到候选点的局部位置、局部法线。
        Vector3 position = vertices[a] * w + vertices[b] * u + vertices[c] * v;
        Vector3 normal = normals[a] * w + normals[b] * u + normals[c] * v;

        // 当前角色保持单位缩放；位置和法线一起从mesh1局部空间变到世界空间。
        Vector3 normalWS = sourceMesh.transform.TransformDirection(normal).normalized;

        // 构造手动发射参数：位置、初速度、是否让Shape再加工。
        var parameters = new ParticleSystem.EmitParams
        {
            // 世界位置 + 沿法线外移0.015，避免粒子卡在皮肤里。
            position = sourceMesh.transform.TransformPoint(position) + normalWS * 0.015f,

            // 初速度沿法线缓慢散开。
            velocity = normalWS * Random.Range(0.15f, 0.35f),

            // 关键：位置已经是算好的世界位置，不能让Shape再改一遍。
            applyShapeToPosition = false
        };

        // 显式传入已通过检查的世界位置；颜色、大小与寿命继续由ConfigureAppearance配置的原生模块提供。
        particles.Emit(parameters, 1);
    }

    /// <summary>角色重置或重播时调用，清空现有粒子和不足一次的候选次数，不停止系统模拟。</summary>
    public void ClearParticles()
    {
        remainingAttempts = 0f;
        particles.Clear(true);
    }

    /// <summary>组件停用后不再调用LateUpdate生成火星，已有粒子由原生系统继续模拟。</summary>
    private void OnDisable()
    {
        remainingAttempts = 0f;
    }

    /// <summary>退出场景时释放为BakeMesh创建的网格。</summary>
    private void OnDestroy()
    {
        Destroy(bakedMesh);
    }
}
