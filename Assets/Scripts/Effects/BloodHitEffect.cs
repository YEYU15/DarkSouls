using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>角色实际扣血后，从背向攻击者的身体表面向身后喷出血滴，并混入挥刀切向；地面和墙面碰撞交给BloodGroundMarks生成短暂血迹。</summary>
public class BloodHitEffect : MonoBehaviour
{
    /// <summary>使用原生URP粒子Shader和透明血滴图集的材质，不开启发光。</summary>
    [SerializeField]
    private Material bloodMaterial = null;

    /// <summary>落地后使用的平面血迹材质，与空中血滴分别使用各自的图集。</summary>
    [SerializeField]
    private Material groundBloodMaterial = null;

    /// <summary>碰到墙面时使用的血迹材质，图集里的流痕统一朝下，与地面图集分开。</summary>
    [SerializeField]
    private Material wallBloodMaterial = null;

    /// <summary>每次实际扣血时一次发射的血滴数量。</summary>
    [SerializeField, Min(1)]
    private int particlesPerHit = 64;

    /// <summary>出生面片尺寸范围，图集透明留白会让实际可见血滴更小。</summary>
    [SerializeField]
    private Vector2 startSizeRange = new Vector2(0.08f, 0.14f);

    /// <summary>本角色复用的粒子系统；世界空间模拟让旧血滴不会跟着角色或下一次命中位置移动。</summary>
    private ParticleSystem particles;

    /// <summary>Unity在角色初始化时创建独立子节点，再依次配置血滴运动、外观和表面碰撞；此时不喷血。</summary>
    private void Awake()
    {
        // 新建独立的"喷血口"节点：血要从命中点喷，不能挪角色本体。
        var node = new GameObject("Blood Spray");

        // 挂到角色下面当子节点；false=保持局部坐标，初始位置不弹。
        node.transform.SetParent(transform, false);

        // 挂粒子系统（会自动补 ParticleSystemRenderer），存起来供 Play 使用。
        particles = node.AddComponent<ParticleSystem>();

        // AddComponent 会先模拟一帧，先停住，等配置完再喷。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // 配好运动、外观、碰撞、渲染；配完不 Play，等挨打时手动喷。
        ConfigureParticles();
        // 碰撞消息发送给粒子所在节点，因此把接收组件也放在Blood Spray上。
        node.AddComponent<BloodGroundMarks>().Initialize(particles, groundBloodMaterial, wallBloodMaterial);
    }

    /// <summary>Awake调用本方法：关闭自动发射，用锥形散布和重力表现短促血滴，以图集、透明淡出和轻微拉伸表现液体。</summary>
    private void ConfigureParticles()
    {
        var main = particles.main;

        // 循环一周期1秒；不循环、不自动播，只在挨打时手动发射。
        main.duration = 1f;
        main.loop = false;
        main.playOnAwake = false;

        // World空间：血喷出去后留在世界，角色移动、下次挨打换位置，旧血滴都不跟着走。
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        // 初速度随机2.5~4.5，让血滴更快喷向受击者身后，并形成更分散的实际落点。
        main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);

        // 寿命1.1~1.45秒：提高速度后，向上散开的血滴需要更久落地，避免还没碰到地面就消失。
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 1.45f);

        // 尺寸随机，每颗血滴大小不同。
        main.startSize = new ParticleSystem.MinMaxCurve(startSizeRange.x, startSizeRange.y);

        // 出生旋转随机0~2π，每颗血滴朝向不同。
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);

        // 出生色在暗红和白之间随机，配合材质里的红色血图，形成深浅不一。
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.65f, 0.5f, 0.5f, 1f), Color.white);

        // 重力倍率1.4让短命血滴更快落地；这是效果参数，不表示血液的质量更大。
        main.gravityModifier = 1.4f;

        // 同时存在的粒子上限，防止连击时堆积过多。
        main.maxParticles = 128;

        // 只有Play收到实际扣血通知时才Emit，不使用每秒发射，也不在挥刀时预先播放。
        var emission = particles.emission;
        emission.enabled = false;

        // 锥形从一个小圆口散开；配合Play里的LookRotation，锥形朝向就是打击方向。
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 40f;
        shape.radius = 0.035f;

        // 前半段保持清晰，末尾快速淡出；不使用发光或加法混合，避免血滴变成红色火花。
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.65f, 0.65f, 0.65f), 1f) },
            // alpha：0~55%寿命全不透明，之后淡出到0，不是一出生就半透明。
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
        var color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        // 每颗血滴随机选择一格，寿命期间不切换形状；只传UV，不需要两帧之间的图集混合。
        var sheet = particles.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;
        // 2×2=4格；startFrame随机0~4对应4格，每颗出生随机选一格。
        sheet.numTilesX = 2;
        sheet.numTilesY = 2;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 4f);
        // frameOverTime=0：选完锁定，寿命期间不换格。
        sheet.frameOverTime = 0f;
        sheet.uvChannelMask = UVChannelFlags.UV0;

        // 碰到地面或障碍物就结束空中血滴，并通知同节点的BloodGroundMarks生成地面或墙面血迹。
        var collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        // 血滴数量较少，使用High取得实际交点和法线，供平面血迹贴到地面或墙面。
        collision.quality = ParticleSystemCollisionQuality.High;
        collision.sendCollisionMessages = true;
        // 只和Ground、Obstacle层碰撞，其他层忽略。
        collision.collidesWith = LayerMask.GetMask("Ground", "Obstacle");
        // 不反弹，碰到就停。
        collision.bounce = 0f;
        // lifetimeLoss=1：碰撞直接扣光寿命，碰一下就消失。
        collision.lifetimeLoss = 1f;
        collision.radiusScale = 0.1f;

        var renderer = particles.GetComponent<ParticleSystemRenderer>();

        // 用原生URP粒子材质（不是自定义余烬Shader）。
        renderer.sharedMaterial = bloodMaterial;

        // Stretch：按速度轻微拉长，快速飞的血滴带一点拖影。
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        // 相机移动不参与拉伸，避免镜头一动全场拉长。
        renderer.cameraVelocityScale = 0f;
        // 缩小拉伸量到0.008，避免小血滴仍被拉成很大的长条。
        renderer.velocityScale = 0.008f;
        renderer.lengthScale = 1f;
        // 拉伸方向跟随速度方向。
        renderer.freeformStretching = true;
        // 按到相机距离排序，透明粒子的正确叠加顺序。
        renderer.sortMode = ParticleSystemSortMode.Distance;

        // 血滴不投影、不接收阴影。
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // 原生URP粒子Shader读取位置、法线、颜色和UV，与自定义余烬Shader的输入有所不同。
        // 多传了Normal：原生URP粒子Shader需要法线做光照/方向计算，自定义余烬Shader纯自发光不需要。
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        });
    }

    /// <summary>ActorManager.HitOrDie确认实际扣血后调用；移动发射节点并让其正Z轴朝向打击方向，一次发射血滴，旧血滴继续留在世界空间。</summary>
    /// <param name="hitPosition">武器与身体触发器重叠时估算的世界位置。</param>
    /// <param name="hitDirection">以远离攻击者为主，结合少量武器挥动切向和向下分量的非零世界方向。</param>
    public void Play(Vector3 hitPosition, Vector3 hitDirection)
    {
        particles.transform.SetPositionAndRotation(hitPosition, Quaternion.LookRotation(hitDirection));
        particles.Play();
        particles.Emit(particlesPerHit);
    }
}
