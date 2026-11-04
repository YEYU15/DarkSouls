using UnityEngine;

/// <summary>S6b新增：从mesh1的蒙皮表面发射火星，并按统一消融进度开关发射。</summary>
[RequireComponent(typeof(S6a_SparkEmitter))]
public class S6b_SurfaceSparks : MonoBehaviour
{
    /// <summary>S6b新增：右侧角色的统一消融组件，本脚本只读取它的进度和启用状态。</summary>
    [SerializeField]
    private S5c2_DissolveGroup dissolveGroup = null;

    /// <summary>S6b新增：作为发射表面的mesh1蒙皮渲染器，新粒子的出生位置随它的动画变化。</summary>
    [SerializeField]
    private SkinnedMeshRenderer sourceMesh = null;

    /// <summary>S6b新增：S6a脚本在Awake中创建的粒子系统，本脚本在Start取得并继续配置。</summary>
    private ParticleSystem particles;

    // S6b新增：场景内的Awake先执行；到Start时，S6a已经创建并配置好原生粒子系统。
    // S6a_SparkEmitter.Awake()      → AddComponent<ParticleSystem>() 创建粒子系统
    // S6b_SurfaceSparks.Start()     → GetComponent<ParticleSystem>() 拿到它
    private void Start()
    {
        particles = GetComponent<ParticleSystem>();

        // 先停并清空，避免S6a留下的圆锥发射粒子混进来；配置完再Play。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 拿到 Shape 模块，准备把 S6a 的圆锥发射换成蒙皮表面发射。
        var shape = particles.shape;

        // 形状类型改为“蒙皮网格表面”：粒子从会做骨骼动画的模型表面出生，而不是从圆锥口喷。
        shape.shapeType = ParticleSystemShapeType.SkinnedMeshRenderer;

        // 绑定具体模型：粒子从 sourceMesh 当前变形后的表面采样，出生点跟着角色动画走。
        shape.skinnedMeshRenderer = sourceMesh;

        // 从三角面内部取点，粒子均匀铺满整个表面，而不是只集中在顶点上。
        shape.meshShapeType = ParticleSystemMeshShapeType.Triangle;

        // 关掉网格顶点色，火星颜色只由 S6a 的 colorOverLifetime 渐变控制，避免被网格颜色干扰。
        shape.useMeshColors = false;

        // 沿法线向外偏移一点，避免粒子正好卡在皮肤表面被深度剔除。
        shape.normalOffset = 0.015f;

        // S6b新增：沿表面法线缓慢散开，再叠加世界上方速度，让火星离开身体后向上飘。
        var main = particles.main;

        // 出生初速度比S6a小很多：从表面缓慢渗出，不是喷射。
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);

        // 拿到“速度随生命周期”模块，给所有粒子叠一个恒定的世界上方速度。
        var velocity = particles.velocityOverLifetime;

        // 打开模块，否则下面设的速度不生效。
        velocity.enabled = true;

        // 用世界空间：不管节点/角色怎么转，火星永远往“世界上方”飘，不跟着歪。
        velocity.space = ParticleSystemSimulationSpace.World;

        // 恒定向上速度 0.5；配合很小的 startSpeed，火星从皮肤渗出后被“上升气流”推着往上走。
        velocity.y = 0.5f;

        // S6b新增：先关闭发射再播放模拟，Update会按当前消融进度决定是否生成新粒子。
        // 这样S6a的rateOverTime不会直接冒粒子，发射权交给下面的Update。
        var emission = particles.emission;

        // 关掉自动发射：只是不再生成新粒子，已有的粒子仍会继续飞完寿命，不会“啪”一下消失。
        emission.enabled = false;

        // 让整个系统跑起来（模拟、颜色渐变、速度都生效），但因为发射关着，此刻不会冒新粒子。
        particles.Play();
    }

    // S6b新增：Unity每帧调用Update；只读取进度，不替代S5c2向材质写入参数的工作。
    private void Update()
    {
        float amount = dissolveGroup.DissolveAmount;
        var emission = particles.emission;

        // S6b新增：只在消融中途且统一进度组件启用时发射；关闭发射不会清掉已有粒子。
        // amount=0（没开始烧）和amount=1（烧完）都不冒，中途才冒。
        emission.enabled = dissolveGroup.isActiveAndEnabled && amount > 0f && amount < 1f;
    }

    // S6b新增：停用本组件也停止生成火星；已有粒子继续模拟，直到各自寿命结束。
    private void OnDisable()
    {
        // S6b新增：组件可能在Start之前就被停用，此时还没有取得粒子系统。
        if (particles != null)
        {
            var emission = particles.emission;
            emission.enabled = false;
        }
    }
}