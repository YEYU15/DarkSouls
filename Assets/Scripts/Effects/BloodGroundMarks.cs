using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>接收空中血滴的原生碰撞消息，在实际交点生成地面或墙面血迹；血迹保留20秒并淡出，不跟随尸体隐藏。</summary>
public class BloodGroundMarks : MonoBehaviour
{
    /// <summary>提供实际交点、表面法线和碰撞消息的空中血滴系统。</summary>
    private ParticleSystem sourceParticles;

    /// <summary>独立世界节点上的地面血迹粒子系统，每个角色最多同时保留512处地面血迹。</summary>
    private ParticleSystem marks;

    /// <summary>使用独立墙面图集的粒子系统，每个角色最多同时保留512处墙面血迹。</summary>
    private ParticleSystem wallMarks;

    /// <summary>复用列表读取这一帧碰到同一物体的血滴，避免每次碰撞重新创建列表。</summary>
    private readonly List<ParticleCollisionEvent> collisionEvents = new List<ParticleCollisionEvent>();

    /// <summary>BloodHitEffect.Awake调用，绑定血滴来源并分别创建地面、墙面血迹系统；只有收到实际碰撞才生成血迹。</summary>
    public void Initialize(ParticleSystem source, Material groundMaterial, Material wallMaterial)
    {
        sourceParticles = source;
        marks = CreateMarks("Blood Ground Marks", groundMaterial, false);
        wallMarks = CreateMarks("Blood Wall Marks", wallMaterial, true);
    }

    /// <summary>Initialize调用，使用指定材质创建静止平面粒子系统；地面与墙面共用寿命、图集格数和淡出配置。</summary>
    /// <param name="isWall">墙面使用固定Quad网格，地面使用已验证的世界对齐原生面片。</param>
    private ParticleSystem CreateMarks(string nodeName, Material material, bool isWall)
    {
        // 不挂在敌人下面：敌人消融后SetActive(false)，地面和墙面血迹仍按自己的寿命淡出。
        // 血迹是“留在世界里的痕迹”，不该跟着尸体一起消失。
        var node = new GameObject(nodeName);
        var marks = node.AddComponent<ParticleSystem>();
        marks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = marks.main;

        // 循环；不自动播，由CreateMarks末尾手动Play。
        main.loop = true;
        main.playOnAwake = false;

        // 世界空间：血迹固定在落点，不跟任何物体移动。
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        // 离开镜头仍计时：血迹在屏幕外也要正常淡出，不能“回来又变新”。
        main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;

        // 出生速度0、重力0：血迹静止贴在碰撞表面，不飞不落。
        main.startSpeed = 0f;
        main.gravityModifier = 0f;

        // 寿命20秒；面片尺寸随机0.4~0.7，图集里的透明留白会让可见血斑比面片更小。
        main.startLifetime = 20f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.4f, 0.7f);

        // 允许3D旋转：按碰撞法线把Quad贴到地面或墙面上。
        main.startRotation3D = true;

        // 同时最多512处血迹，增加每次喷血数量后，连续命中仍能留下新血迹。
        main.maxParticles = 512;

        // 关掉自动发射和Shape：血迹只由OnParticleCollision手动Emit，不随机撒。
        var emission = marks.emission;
        emission.enabled = false;
        var shape = marks.shape;
        shape.enabled = false;

        // 前15秒保留，最后5秒淡出；离开镜头仍计时，打开背包暂停游戏时停止计时。
        // alpha：0~75%寿命全不透明，75%~100%淡出。
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) });
        var color = marks.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        var sheet = marks.textureSheetAnimation;
        sheet.enabled = true;
        sheet.mode = ParticleSystemAnimationMode.Grid;
        sheet.animation = ParticleSystemAnimationType.WholeSheet;

        // 地面和墙面各自使用4×4图集，每处交点随机选一种形状。
        // startFrame 0~16 对应16格；frameOverTime=0 选完锁定，寿命期间不换。
        sheet.numTilesX = 4;
        sheet.numTilesY = 4;
        sheet.startFrame = new ParticleSystem.MinMaxCurve(0f, 16f);
        sheet.frameOverTime = 0f;
        sheet.uvChannelMask = UVChannelFlags.UV0;

        // 地面保留已验证的原生面片路径；墙面使用固定Quad，让rotation3D直接把整张网格旋转到墙面上。
        var renderer = marks.GetComponent<ParticleSystemRenderer>();

        // 渲染模式分流：
        // - 地面：继续用 Billboard。地面血迹不需要贴合某个碰撞曲面，Billboard 的朝向规则在这里够用，且是已经验证过的路径，不动它。
        // - 墙面：改用 Mesh。Billboard 模式下面片朝向由 Render Alignment 的 Billboard 规则决定，
        //   rotation3D 算出的 LookRotation 无法可靠地决定面片法线，导致血迹侧着、只在某些斜角才看到图案。
        //   换成 Mesh 后，粒子的变换直接作用在真实网格上，LookRotation 才能真正把网格法线对准墙法线。
        renderer.renderMode = isWall ? ParticleSystemRenderMode.Mesh : ParticleSystemRenderMode.Billboard;

        if (isWall)
        {
            // 指定一张真实的平面网格。Quad 的本地平面在 XY、法线沿本地 +Z，
            // 配合 collision 处算出的 LookRotation(normal, upProjected)，本地 +Z 对准墙外法线，
            // Quad 平面即与墙面平行；本地 +Y 尽量朝上，图案里的流痕方向得以保持朝下。
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");

            // 墙面先使用普通网格粒子路径，关闭 Mesh GPU Instancing，密集时的实际稳定性仍需在 Unity 验证。
            // 注意：关闭 Instancing 与“面片朝向/是否贴墙”无关，它只影响绘制路径与批次；
            // 目前连续命中不闪，但不能据此断定之前闪烁的具体 Unity 内部环节，也不能确定关闭 Instancing 单独起了多少作用。
            renderer.enableGPUInstancing = false;
        }

        // 世界空间对齐：Quad按世界方向摆放，不跟相机。
        renderer.alignment = ParticleSystemRenderSpace.World;

        renderer.sharedMaterial = material;
        // 保留按出生时间排序；材质使用原生Multiply混合，让重叠血迹的颜色不再依赖彼此的绘制先后。
        renderer.sortMode = ParticleSystemSortMode.YoungestInFront;

        // 血迹不投影、不接收阴影。
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // 原生URP粒子Shader读取位置、法线、颜色和UV。
        renderer.SetActiveVertexStreams(new List<ParticleSystemVertexStream>
        {
            ParticleSystemVertexStream.Position,
            ParticleSystemVertexStream.Normal,
            ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV
        });

        // 系统跑起来，但发射关着，等碰撞事件手动Emit。
        marks.Play();
        return marks;
    }

    /// <summary>Unity在血滴碰撞后调用；朝上表面使用地面血斑，侧面使用向下流痕的墙面血迹，朝下的天花板不留痕。</summary>
    private void OnParticleCollision(GameObject other)
    {
        // 一次可能有多颗血滴同时撞到同一个物体，取这一帧碰到 other 的所有血滴碰撞事件，填进复用的列表。
        int count = sourceParticles.GetCollisionEvents(other, collisionEvents);

        for (int i = 0; i < count; i++)
        {
            // 逐个取碰撞事件，拿法线。
            ParticleCollisionEvent collision = collisionEvents[i];
            Vector3 normal = collision.normal;

            // 保留地面和墙面，只跳过明显朝下的天花板。
            if (normal.y < -0.4f)
                continue;

            bool isGround = normal.y >= 0.4f;
            // 血迹用的是一个方片（Quad），默认是“竖着朝前”的。
            // 地面血迹要让它“平躺在地面上”：
            //   1) FromToRotation(Vector3.forward, normal)：把方片从“朝前”转到“朝上”，平躺到地面。
            //   2) AngleAxis(随机0~360°, normal)：再在地面平面里随机转一圈，
            //      每处血迹朝向不同，不会看起来像复制粘贴。
            // 墙面：局部Z轴对齐法线，局部Y轴对齐世界向上在墙面上的投影，让图案下端的流痕朝下。
            Quaternion rotation = isGround
                ? Quaternion.AngleAxis(Random.Range(0f, 360f), normal) * Quaternion.FromToRotation(Vector3.forward, normal)
                : Quaternion.LookRotation(normal, Vector3.ProjectOnPlane(Vector3.up, normal));

            var parameters = new ParticleSystem.EmitParams
            {
                // 沿法线离开表面4毫米，减少与碰撞表面重叠；3厘米对照未改善闪烁，恢复原间距。
                position = collision.intersection + normal * 0.004f,
                rotation3D = rotation.eulerAngles,
                velocity = Vector3.zero
            };

            // 手动生成1处血迹，位置/旋转由碰撞事件决定。
            (isGround ? marks : wallMarks).Emit(parameters, 1);
        }
    }

    /// <summary>角色销毁或卸载场景时清理独立血迹节点；仅隐藏敌人不会触发本方法，血迹会继续自然淡出。</summary>
    private void OnDestroy()
    {
        // 销毁独立的世界节点，释放血迹粒子系统。
        if (marks != null)
            Destroy(marks.gameObject);
        if (wallMarks != null)
            Destroy(wallMarks.gameObject);
    }
}
