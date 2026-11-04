using UnityEngine;
using UnityEngine.Rendering;

/// <summary>S6e新增：复用原生粒子模块，让边缘火星具有不规则炭屑外观和轻微漂移。</summary>
[RequireComponent(typeof(S6c_EdgeSparks))]
[DefaultExecutionOrder(100)]
public class S6e_EmberAppearance : MonoBehaviour
{
    /// <summary>S6e新增：出生面片的尺寸范围；图集留白和寿命收缩还会减小实际可见炭屑。</summary>
    [SerializeField]
    private Vector2 startSizeRange = new Vector2(0.07f, 0.17f);

    /// <summary>S6e新增：每秒尝试的候选点数量；只有通过余烬窄带筛选的点才生成火星。</summary>
    [SerializeField, Min(1f)]
    private float candidateSamplesPerSecond = 640f;

    /// <summary>S6e新增：S6a在Awake创建的粒子系统，继续由S6c决定出生位置。</summary>
    private ParticleSystem particles;

    /// <summary>S6e新增：读取出生位置预览状态，避免外观模块干扰原来的验证。</summary>
    private S6c_EdgeSparks edgeSparks;

    /// <summary>S6e新增：设置轻微速度拉伸；预览出生位置时改回普通Billboard。</summary>
    private ParticleSystemRenderer particleRenderer;

    // S6e新增：执行顺序100让本Awake晚于S6a创建粒子；此处的重力也会被S6c.Start记住。
    private void Awake()
    {
        // 拿到S6a创建的粒子系统。
        particles = GetComponent<ParticleSystem>();

        // 拿到S6c，后面要读它的预览状态、改它的取样频率。
        edgeSparks = GetComponent<S6c_EdgeSparks>();

        // 拿到渲染器，后面要改渲染模式和拉伸参数。
        particleRenderer = GetComponent<ParticleSystemRenderer>();

        // 配外观：只改粒子长什么样，不碰出生位置。
        ConfigureAppearance();
    }

    // S6e新增：Awake调用本方法，修改出生差异、寿命变化与图集UV；不参与边缘筛选。
    private void ConfigureAppearance()
    {
        var main = particles.main;

        // 寿命拉长到0.65~1.8秒：炭屑要飘一会儿，不是一闪就没。
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.65f, 1.8f);

        // S6e新增：图集每格有透明留白，实际炭屑比整个粒子面片小。
        main.startSize = new ParticleSystem.MinMaxCurve(startSizeRange.x, startSizeRange.y);

        // S6e新增：增加可同时存活的粒子上限，避免提高取样频率后仍被原来的80颗限制。
        main.maxParticles = 240;

        // 出生旋转随机0~2π：每片炭屑朝向不同，不整齐。
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        // 重力几乎为0（-0.004）：炭屑基本不升不降，靠Noise轻微漂移。
        main.gravityModifier = -0.004f;

        // S6e新增：出生色渐变——注意时间轴不是"寿命"，而是"随机取色的分布区间"。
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

        // S6e新增：尺寸随寿命变化——曲线值乘到出生尺寸上，所以1=原尺寸，0=消失。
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

        // S6e新增：每颗粒子从2×2图集中随机选一格；Frame over Time为0，寿命期间不切换形状。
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

        // S6e新增：短距离速度拉伸由原生Renderer生成面片，不需要自定义拖尾。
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
    }

    // S6e新增：本Start晚于S6c.Start，覆盖它配置的统一上升速度，再启用原生Noise。
    private void Start()
    {
        // S6e新增：只提高本场景的候选取样频率，旧场景继续使用S6c默认的每秒160次。
        edgeSparks.SamplesPerSecond = candidateSamplesPerSecond;

        // 覆盖S6c设的“统一向上0.5”，改成三轴小幅随机速度。
        var velocity = particles.velocityOverLifetime;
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

        // 噪声影响随寿命衰减：活着时飘得明显，快熄灭时安静下来。
        noise.damping = true;

        // 只1层噪声、低质量采样：够看、省性能，炭屑这种小东西不需要多层细节。
        noise.octaveCount = 1;
        noise.quality = ParticleSystemNoiseQuality.Low;

        // 噪声只推动位置，不改旋转和大小（旋转归rotationOverLifetime、大小归sizeOverLifetime管）。
        noise.positionAmount = 1f;
        noise.rotationAmount = 0f;
        noise.sizeAmount = 0f;
    }

    // S6e新增：本LateUpdate晚于S6c，预览时关掉额外漂移和拉伸，取消预览后恢复。
    private void LateUpdate()
    {
        // 读S6c的预览开关。
        bool preview = edgeSparks.PreviewBirthPositions;

        // 预览时关噪声：粒子停在出生点，方便看清位置。
        var noise = particles.noise;
        noise.enabled = !preview;

        // 预览时用Billboard（不拉伸），正常时用Stretch。
        particleRenderer.renderMode = preview ? ParticleSystemRenderMode.Billboard : ParticleSystemRenderMode.Stretch;
    }
}