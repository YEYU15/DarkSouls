using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>S6a新增：进入Play时配置原生粒子系统，供独立火星Shader练习使用。</summary>
public class S6a_SparkEmitter : MonoBehaviour
{
    /// <summary>S6a新增：分配给粒子渲染器的S6a火星材质，粒子颜色通过顶点数据传给这个材质的Shader。</summary>
    [SerializeField]
    private Material sparkMaterial = null;

    // S6a新增：Unity进入Play时调用Awake；配置完成后，由原生粒子系统负责每帧运动和寿命变化。
    private void Awake()
    {
        // S6a新增：练习节点起初只有本脚本；添加粒子系统时，Unity也会创建它的粒子渲染器。
        var particles = gameObject.AddComponent<ParticleSystem>();

        // S6a新增：AddComponent 会立刻开始模拟一帧，先 Stop 并清空，
        // 等所有配置设完再 Play，避免冒出配置错位的粒子。
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        // S6a新增：主模块——火星整体的"物理规则"。
        var main = particles.main;

        // 一个循环的时长，配合 loop 无限重复。
        main.duration = 5f;

        // 循环播放，持续冒火星。
        main.loop = true;

        // 不自动播；配置完下面手动 Play()。
        main.playOnAwake = false;

        // S6a新增：World 表示粒子发射后不跟着节点走，
        // 火星会留在世界空间中继续飘，像真的脱落。
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        // 同时存在的粒子上限，防止性能爆炸。
        main.maxParticles = 80;

        // S6a新增：以下三项用 MinMaxCurve 给范围，每颗粒子随机取值，
        // 大小/速度/寿命有自然差异，不会整齐划一。
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.08f);

        // S6a新增：出生颜色是白色（乘法单位元），
        // 真正的颜色由下面 colorOverLifetime 的渐变决定。
        main.startColor = Color.white;

        // S6a新增：负重力让火星轻微上浮；
        // 场景把节点X旋转设为-90度，使圆锥沿世界上方发射。
        main.gravityModifier = -0.025f;

        // S6a新增：发射模块——持续按速率冒火星，不是一次性爆发。
        var emission = particles.emission;

        // 每秒 14 颗。
        emission.rateOverTime = 14f;

        // S6a新增：形状模块——决定粒子"从哪里、朝哪个方向"发射。
        // 不配置的话默认是球体/球面，火星会朝四面八方乱喷。
        var shape = particles.shape;

        // 打开形状模块。默认是启用的，但显式写出来，
        shape.enabled = true;

        // 圆锥：火星从一个锥形区域里散开喷出，而不是从一个点沿直线喷。
        // 圆锥是"余烬迸发/喷口喷射"最常用的形状——有方向性，但有扩散。
        shape.shapeType = ParticleSystemShapeType.Cone;

        // 圆锥张角，控制散开的程度。
        shape.angle = 18f;

        // 喷口半径，火星从一个小圆口迸出。
        shape.radius = 0.18f;

        // S6a新增：时间0代表出生，1代表寿命结束；RGB从浅黄变到橙红，Alpha最后降到0。
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                // 出生：浅黄（最热）
                new GradientColorKey(new Color(1f, 0.8f, 0.3f), 0f),
                // 半程：橙红
                new GradientColorKey(new Color(1f, 0.22f, 0.025f), 0.5f),
                // 结束：暗红（快熄灭）
                new GradientColorKey(new Color(0.35f, 0.025f, 0.005f), 1f)
            },
            new[]
            {
                // 出生：不透明
                new GradientAlphaKey(1f, 0f),
                // 前15%：仍不透明
                new GradientAlphaKey(1f, 0.15f),
                // 寿命末段淡出到 0
                new GradientAlphaKey(0f, 1f)
            });

        // S6a新增：把渐变交给 colorOverLifetime，
        // 引擎每帧按粒子寿命查表，算出"当前颜色"写进顶点流。
        var colorOverLifetime = particles.colorOverLifetime;
        colorOverLifetime.enabled = true;
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

        // S6a新增：粒子渲染器——决定"用什么材质画、怎么画、传哪些顶点数据给GPU"。
        var particleRenderer = particles.GetComponent<ParticleSystemRenderer>();

        // 挂上火星材质，粒子用其中的 S6a_Spark Shader 来画；sharedMaterial 不复制实例，省内存。
        particleRenderer.sharedMaterial = sparkMaterial;

        // Billboard：每颗粒子渲染成始终朝向相机的方形面片，Shader 用它的 UV 做圆形遮罩。
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;

        // 只传 Shader 需要的位置、颜色、UV；这三项必须和 S6a_Spark 的 Attributes 一一对应，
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

        // 配置全部设完才开播；前面 Stop 按住，这里放开——漏了这句一颗都不冒。
        particles.Play();
    }
}