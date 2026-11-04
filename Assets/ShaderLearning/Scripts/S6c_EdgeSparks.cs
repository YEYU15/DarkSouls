using System.Collections.Generic;
using UnityEngine;

/// <summary>S6c新增：在mesh1蒙皮表面取候选点，只有噪声值落在余烬窄带内时才生成火星。</summary>
// S6c新增：整体流程（和 S6c_EdgeSparkMask 的区别：不用遮罩贴图，CPU 端自己算、自己发射）
//
// 目标：火星只从"正在烧的那条边"冒出，位置和画面上消融的边缘对齐。
//
// Start（准备）：
//   拿到S6a的粒子系统 → 关掉自动发射和Shape（出生点改由本脚本算）
//   → 保留上飘速度 → Play()让系统跑起来但此刻不冒粒子
//   → 缓存三角形索引/UV（不随动画变，只读一次）→ 准备一块空Mesh
//
// LateUpdate（每帧，动画更新后执行）：
//   读消融进度，没开始/已烧完 → 不生成
//   → 按时间累积"尝试次数"（160次/秒，预览1600，乘deltaTime保证帧率无关）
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
[RequireComponent(typeof(S6a_SparkEmitter))]
public class S6c_EdgeSparks : MonoBehaviour
{
    /// <summary>S6c新增：提供身体和装备共用的消融进度及启用状态。</summary>
    [SerializeField]
    private S5c2_DissolveGroup dissolveGroup = null;

    /// <summary>S6c新增：作为取样来源的mesh1蒙皮渲染器，使用它的当前形状和实际材质。</summary>
    [SerializeField]
    private SkinnedMeshRenderer sourceMesh = null;

    /// <summary>S6c新增：验证时勾选，增加取样并让火星短暂留在出生位置，便于对照余烬窄带。</summary>
    [SerializeField]
    private bool previewBirthPositions = false;

    /// <summary>S6e新增：供外观配置脚本读取预览状态，预览出生位置时同时关闭噪声漂移和速度拉伸。</summary>
    public bool PreviewBirthPositions => previewBirthPositions;

    /// <summary>S6e新增：普通模式每秒尝试的候选点数量；旧场景默认160，S6e可按画面需要提高。</summary>
    public float SamplesPerSecond { get; set; } = 160f;

    /// <summary>S6c新增：S6a在Awake创建并配置的火星粒子系统。</summary>
    private ParticleSystem particles;

    /// <summary>S6c新增：接收当前蒙皮姿势的临时网格，退出场景时释放。</summary>
    private Mesh bakedMesh;

    /// <summary>S6c新增：mesh1的三角形顶点索引，启动时读取一次。</summary>
    private int[] triangles;

    /// <summary>S6c新增：mesh1的第一组UV，与身体Shader的TEXCOORD0对应。</summary>
    private Vector2[] uvs;

    /// <summary>S6c新增：复用列表接收当前姿势的顶点位置，坐标相对sourceMesh。</summary>
    private readonly List<Vector3> vertices = new List<Vector3>();

    /// <summary>S6c新增：复用列表接收当前姿势的顶点法线，用于向表面外偏移和散开。</summary>
    private readonly List<Vector3> normals = new List<Vector3>();

    /// <summary>S6c新增：保留不足一次的候选取样次数，让每秒尝试数量不依赖帧率。</summary>
    private float remainingAttempts = 0f;

    /// <summary>S6c新增：S6a配置的重力倍率，退出出生位置预览时恢复这个值。</summary>
    private float normalGravityModifier;

    // S6c新增：Unity完成S6a的Awake后调用Start；关闭自动发射，由本脚本决定每次Emit。
    private void Start()
    {
        // 拿到S6a创建的粒子系统，先停掉它自己的圆锥发射。
        particles = GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 关掉原生发射：不再按 rateOverTime 自动冒，改由本脚本手动 Emit。
        var emission = particles.emission;
        emission.enabled = false;

        // 关掉Shape：本脚本自己算出生位置，不需要Shape再加工。
        var shape = particles.shape;
        shape.enabled = false;

        // 清掉S6b可能挂上的遮罩贴图（本方案不用遮罩，靠CPU筛选）。
        shape.texture = null;

        // 记下S6a配的重力倍率，预览模式要临时改成0，退出预览时恢复。
        normalGravityModifier = particles.main.gravityModifier.constant;

        // 保留S6b的上飘速度：火星出生后仍向上飘。
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.y = 0.5f;

        // 系统跑起来（模拟、颜色渐变、速度生效），但发射和Shape都关着，此刻不冒粒子。
        particles.Play();

        // 缓存网格拓扑和UV：这两样不随动画变，只读一次。
        triangles = sourceMesh.sharedMesh.triangles;
        uvs = sourceMesh.sharedMesh.uv;

        // 准备一块空Mesh，之后每帧把当前骨骼姿势烘进来（顶点位置会变）。
        bakedMesh = new Mesh();
        bakedMesh.name = "S6c Runtime Skinned Mesh";
    }

    // S6c新增：LateUpdate在本帧动画更新后读取姿势，随后调用TryEmitSample筛选候选点。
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

        // S6c新增：预览时取消向上速度和重力，并增加候选点，方便观察短暂的出生位置。
        var velocity = particles.velocityOverLifetime;
        velocity.enabled = !previewBirthPositions;

        var main = particles.main;
        main.gravityModifier = previewBirthPositions ? 0f : normalGravityModifier;

        // 算这一帧该"摸"几次：当前每秒候选次数 × 这一帧过了多少秒。
        // 乘dt是为了让每秒尝试量不随帧率变——60帧和30帧，每秒摸的次数一样。
        // 预览模式提到1600次/秒：窄带很细，摸得少半天看不到点。
        // S6e新增：普通速率由SamplesPerSecond提供，预览仍使用每秒1600次。
        remainingAttempts += (previewBirthPositions ? 1600f : SamplesPerSecond) * Time.deltaTime;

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

    // S6c新增：用同一组权重插值候选点的位置、法线与UV，再用Shader相同的距离条件决定是否Emit。
    private void TryEmitSample(Texture2D noise, Vector2 scale, Vector2 offset, float threshold, float width)
    {
        // S6c新增：ponytail: 当前等概率选择三角形，细分更密的区域可能更密集；需要均匀面积密度时再按三角形面积加权。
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

        // S6c新增：当前练习角色保持单位缩放；位置和法线一起从mesh1局部空间变到世界空间。
        Vector3 normalWS = sourceMesh.transform.TransformDirection(normal).normalized;

        // 构造手动发射参数：位置、初速度、是否让Shape再加工。
        var parameters = new ParticleSystem.EmitParams
        {
            // 世界位置 + 沿法线外移0.015，避免粒子卡在皮肤里。
            position = sourceMesh.transform.TransformPoint(position) + normalWS * 0.015f,

            // 初速度沿法线缓慢散开；预览模式下不动，方便看清出生点。
            velocity = previewBirthPositions ? Vector3.zero : normalWS * Random.Range(0.15f, 0.35f),

            // 关键：位置已经是算好的世界位置，不能让Shape再改一遍。
            applyShapeToPosition = false
        };

        // S6c新增：预览点只保留0.15秒，减少动画变化和旧出生点对判断的干扰。
        if (previewBirthPositions)
            parameters.startLifetime = 0.15f;

        // S6c新增：显式传入已通过检查的世界位置；颜色、大小与寿命继续由S6a的原生模块提供。
        particles.Emit(parameters, 1);
    }

    // S6c新增：组件停用后不再调用LateUpdate生成火星，已有粒子由原生系统继续模拟。
    private void OnDisable()
    {
        remainingAttempts = 0f;
    }

    // S6c新增：退出场景时释放为BakeMesh创建的网格。
    private void OnDestroy()
    {
        Destroy(bakedMesh);
    }
}
