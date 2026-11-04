using UnityEngine;
using UnityEngine.Rendering;                        // ScriptableRendererFeature / RenderPassEvent / AccessFlags
using UnityEngine.Rendering.RenderGraphModule;      // RenderGraph、TextureHandle、RasterGraphContext
using UnityEngine.Rendering.Universal;              // UniversalResourceData / UniversalCameraData / ScriptableRenderPass

namespace DarkSouls.Rendering
{
    // 这是个 URP 的 RendererFeature，只干一件事：
    //   往 URP 的渲染流程里塞一个"全屏 Pass"，把一张材质画到相机画面上。
    //
    // 它不管雾怎么算，雾的公式全在材质用的 shader 里。
    // 它只负责：挑时机、说清楚要读什么、把数据喂给 shader、画一个全屏三角。
    //
    // 为什么用新版 RenderGraph 而不用老 CommandBuffer：
    //   老写法是"写一行画一行"，资源当场分配，同步靠人管，容易写错也费显存。
    //   新写法拆成两步：
    //     第一步 RecordRenderGraph：只列清单（我要读哪张图、写哪张图），不碰真实纹理；
    //     第二步 SetRenderFunc：真正执行时才把句柄换成真实纹理，开始画。
    //   好处是引擎能提前规划显存、自动加同步；代价是写代码时要清楚"这一步能拿什么、不能拿什么"。
    /// <summary>为全屏高度雾或深度预览提供当前相机深度、正确的全屏UV和显式的相机矩阵。</summary>
    public class HeightFogFeature : ScriptableRendererFeature
    {
        // 全屏材质。Feature 自己不写 shader，算法都在这个材质里。
        // 换成"深度预览"材质，同一套流程就能变成调试工具。
        /// <summary>全屏材质；深度预览使用Hidden/HeightFog/DepthPreview。</summary>
        public Material fullscreenMaterial;

        // 插到哪一步。默认"透明物体之前"：
        //   此时不透明物体已经画完 → 深度已经有了，能采样；
        //   透明物体还没画 → 之后画的透明物正常叠在雾上面，不会被雾盖住。
        /// <summary>在几何已经产生深度后绘制；预览建议BeforeRenderingTransparents，正式合成可按透明物体需求调整。</summary>
        public RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingTransparents;

        /// <summary>开启后由场景HeightFogController提供参数；没有启用的控制物件时不绘制雾。</summary>
        [Tooltip("使用场景中的高度雾控制物件；关闭后继续使用原材质参数。")]
        public bool useSceneController;

        /// <summary>R3第二步起：让局部雾Feature读取LocalFogVolume，默认关闭以保留原高度雾行为。</summary>
        [Tooltip("局部雾Feature启用；由场景LocalFogVolume选择实际雾或路径诊断。")]
        public bool useLocalVolume;

        /// <summary>R3第三步新增：局部雾正式材质；开启路径诊断时仍使用fullscreenMaterial。</summary>
        [Tooltip("Use Local Volume开启时，普通显示使用本材质，路径诊断使用原全屏材质。")]
        public Material localFogMaterial;

        // Pass 实例。Create 里 new 一次，之后每帧复用，省 GC。
        /// <summary>由本Feature持有的渲染Pass。</summary>
        private FullscreenDepthPass m_Pass;

        // 只在这里创建 Pass，不碰任何渲染资源。
        /// <summary>创建Pass；深度需求在入队前声明，使URP安排深度预通道或拷贝。</summary>
        public override void Create()
        {
            m_Pass = new FullscreenDepthPass();
        }

        // 每帧、每个相机都会调一次。这里是"决定画不画"的地方。
        /// <summary>给Game和SceneView相机入队；材质及事件保留原Inspector配置。</summary>
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            // 没拖材质就别画，否则后面空引用。
            if (fullscreenMaterial == null) return;

            // 只给 Game（玩家主视角）和 SceneView（编辑器场景窗口）画雾。
            // 别的相机（Preview 预览窗口、Reflection 反射探针等）都跳过。
            // 不跳过会怎样：Inspector 里的材质预览球蒙上一层灰、反射探针里烤进雾，
            // 而且这些错误特别难查，因为雾本身"看起来是正常的"。
            CameraType type = renderingData.cameraData.cameraType;
            if (type != CameraType.Game && type != CameraType.SceneView) return;

            LocalFogVolume volume = useLocalVolume ? LocalFogVolume.Active : null;
            // R3第二步新增：零缩放没有可逆空间变换；本批诊断只验收透视相机。
            if (useLocalVolume && (volume == null || (!volume.enableFog && !volume.showPathLength)
                || Mathf.Abs(volume.transform.localToWorldMatrix.determinant) < 1e-8f
                || renderingData.cameraData.camera.orthographic)) return;

            // R3第三步新增：同一个局部雾Feature只选择一种材质，不叠加诊断与正式雾。
            Material material = useLocalVolume && !volume.showPathLength ? localFogMaterial : fullscreenMaterial;
            if (material == null) return;

            HeightFogController controller = useSceneController ? HeightFogController.Active : null;
            if (useSceneController && (controller == null || !controller.enableFog)) return;

            // 每帧同步一遍 Inspector 里的最新值（材质、时机可能在运行时改过）。
            m_Pass.Setup(material, controller, volume);
            m_Pass.renderPassEvent = injectionPoint;

            // 告诉 URP："我这个 Pass 要读深度，提前准备好。"
            // 不写这行，后面读到的深度可能是空的或者上一帧的，画面直接黑。
            m_Pass.ConfigureInput(ScriptableRenderPassInput.Depth);

            // 交给 URP，按 renderPassEvent 排进流程。
            renderer.EnqueuePass(m_Pass);
        }

        // ─────────────────────────────────────────────────────────────────
        // 录制阶段和执行阶段之间要传数据，就靠这个类装着。
        // 为什么不能直接传？因为执行回调是 static 的（避免每帧产生 GC），
        // 它只能通过参数拿东西，所以得有个"盒子"把数据从录制搬到执行。
        // ─────────────────────────────────────────────────────────────────
        /// <summary>每次录制保存本相机的数据，不在录制阶段把TextureHandle转换为真实纹理。</summary>
        private sealed class PassData
        {
            /// <summary>本次绘制的材质。</summary>
            public Material material;                    // 用的材质
            /// <summary>本次绘制读取的场景参数；关闭场景控制时为空。</summary>
            public HeightFogController controller;
            /// <summary>R3第二步新增：本次诊断读取的局部雾盒，普通高度雾绘制时为空。</summary>
            public LocalFogVolume volume;
            /// <summary>本次绘制使用的属性块，在执行阶段填充并随Draw命令提交。</summary>
            public MaterialPropertyBlock properties;     // 复用的属性块，执行时先清再填

            /// <summary>URP已安排生产者的可采样相机深度。</summary>
            public TextureHandle depth;                  // 深度图（当普通纹理采样，不当深度附件）
            /// <summary>当前颜色目标，用于与深度纹理比较UV原点。</summary>
            public TextureHandle color;                  // 颜色目标（这里只用来对比 UV 原点）
            /// <summary>本相机的URP数据，用于判断深度RT的投影翻转。</summary>
            public UniversalCameraData cameraData;       // 相机数据，执行时用来判断投影要不要翻转

            // 下面三个是"录制时抄下来，执行时直接用"的值。
            // 为什么不在执行时再查？因为执行时相机可能被换过（比如反射相机），
            // 再查可能拿到错的矩阵。
            /// <summary>录制时的相机视图矩阵。</summary>
            public Matrix4x4 view;                       // 相机视图矩阵
            /// <summary>录制时的相机投影矩阵，执行时转换为GPU投影。</summary>
            public Matrix4x4 projection;                 // 相机投影矩阵
            /// <summary>深度纹理的倒数尺寸和实际尺寸。</summary>
            public Vector4 depthSize;                    // 深度图尺寸：(1/宽, 1/高, 宽, 高)
        }

        // 真正干活的 Pass。两段逻辑：
        //   1) RecordRenderGraph：列清单 + 填 PassData；
        //   2) SetRenderFunc：喂参数 + 画全屏三角。
        // 设计上做了两个取舍：深度只当普通纹理采样（不当深度附件，避免读写冲突），
        // 也不走 input attachment（兼容移动端）。
        /// <summary>读取相机深度并画全屏三角，不绑定深度附件，也不使用input attachment。</summary>
        private sealed class FullscreenDepthPass : ScriptableRenderPass
        {
            // 深度图：每个像素离相机多远。雾计算的第一手输入。
            /// <summary>与Shader中显式声明的纹理名对应。</summary>
            private static readonly int DepthId = Shader.PropertyToID("_HeightFogDepthTexture");
            /// <summary>R3第二步新增：诊断使用去除相机平移的逆矩阵，减轻大坐标重建误差。</summary>
            private static readonly int LocalRelativeInvId = Shader.PropertyToID("_LocalFogRelativeInvViewProjection");
            // 逆 VP 矩阵：屏幕坐标 + 深度 → 世界坐标，用来拿像素的世界高度。
            /// <summary>Shader重建世界位置使用的逆GPU视图投影矩阵。</summary>
            private static readonly int InvViewProjectionId = Shader.PropertyToID("_HeightFogInvViewProjection");
            // 视图矩阵：世界坐标 → 相机坐标，用来算物体离相机的真实距离。
            /// <summary>Shader中计算线性眼空间深度使用的视图矩阵。</summary>
            private static readonly int ViewId = Shader.PropertyToID("_HeightFogView");
            // 相机世界位置：视线起点，和像素世界位置一起决定视线方向和长度。
            /// <summary>Shader中计算视线距离使用的相机世界位置。</summary>
            private static readonly int CameraPositionId = Shader.PropertyToID("_HeightFogCameraPosition");
            // 深度图尺寸，编码成 (1/宽, 1/高, 宽, 高)，用于像素↔UV 换算和半像素偏移。
            /// <summary>深度纹理大小，供Load和采样比较。</summary>
            private static readonly int DepthSizeId = Shader.PropertyToID("_HeightFogDepthSize");
            // UV 翻转修正，编码成 (scaleX, scaleY, biasX, biasY)：
            //   不翻转 → (1, 1, 0, 0)
            //   纵向翻转 → (1, -1, 0, 1)
            // shader 里采样用 uv * scale + bias 就能对齐，处理跨平台 UV 上下颠倒。
            /// <summary>深度源与颜色目标UV原点不同时进行纵向翻转。</summary>
            private static readonly int DepthScaleBiasId = Shader.PropertyToID("_HeightFogDepthScaleBias");

            // 复用一个属性块，省每帧 new 的开销。
            // 但每次用之前必须 Clear()，否则会带上一次相机写入的旧属性。
            /// <summary>复用属性块，避免每帧分配或修改共享材质资产。</summary>
            private readonly MaterialPropertyBlock m_Properties = new MaterialPropertyBlock();
            /// <summary>本次录制使用的材质。</summary>
            private Material m_Material;
            /// <summary>入队阶段选定的场景控制组件，录制时传给本次PassData。</summary>
            private HeightFogController m_Controller;
            /// <summary>R3第二步新增：入队时选定的局部雾盒。</summary>
            private LocalFogVolume m_Volume;

            /// <summary>保持离屏颜色目标，便于在后处理前合成并保留目标原有内容。</summary>
            public FullscreenDepthPass()
            {
                // 【这行很重要】让 URP 给这个 Pass 单独分配一张中间颜色图，别直接往屏幕画。
                //
                // 为什么？
                //   1) 雾用 alpha 混合，需要读目标原有颜色再混；很多平台不允许读屏幕缓冲；
                //   2) 有了中间图，这个 Pass 和前面的步骤就解耦了，URP 最后再统一拷回屏幕。
                //
                // 不写这行会怎样：有的平台直接报错，有的平台不报错但画面全黑或雾完全没效果。
                requiresIntermediateTexture = true;
            }

            // 每帧把最新的材质传进来。
            /// <summary>入队前接收Inspector中选择的材质。</summary>
            public void Setup(Material material, HeightFogController controller, LocalFogVolume volume)
            {
                m_Material = material;
                m_Controller = controller;
                m_Volume = volume;
            }

            // ─────────────────────────────────────────────────────────────────
            // 录制阶段：只列清单，不真正画。
            // 录制阶段只做“声明和登记”，绝不执行；所有 GPU 命令（如 DrawProcedural）都在执行阶段才被真正调用和提交。
            // 这里做三件事：
            //   1) 把资源和数据打包进 PassData；
            //   2) 告诉 builder 我要读哪张图、写哪张图；
            //   3) 把执行回调挂上，等引擎按排期调用。
            // 千万别在这里 Draw / Blit，那是执行阶段的事。
            // ─────────────────────────────────────────────────────────────────
            /// <summary>声明深度读取和颜色读写依赖，执行阶段用属性块绑定本相机的纹理与矩阵。</summary>
            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                // URP 把相机相关的资源都放在 frameData 里，按类型取。
                UniversalResourceData resources = frameData.Get<UniversalResourceData>();
                UniversalCameraData camera = frameData.Get<UniversalCameraData>();

                TextureHandle depth = resources.cameraDepthTexture;
                // 如果这个相机根本没安排深度（比如纯 UI 相机），直接跳过。
                // 这个检查必须在录制阶段做，等执行阶段就晚了。
                if (!depth.IsValid()) return;

                // 开一个渲染 Pass，using 结束时自动提交。
                // out var data 是引擎帮你 new 好的 PassData。
                using (var builder = renderGraph.AddRasterRenderPass<PassData>("HeightFog Fullscreen", out var data))
                {
                    var desc = renderGraph.GetTextureDesc(depth);

                    // ── 打包 PassData ──
                    data.material = m_Material;
                    data.controller = m_Controller;
                    data.volume = m_Volume;
                    data.properties = m_Properties;
                    data.depth = depth;
                    data.color = resources.activeColorTexture;
                    data.cameraData = camera;
                    // 矩阵现在就抄下来。别等执行阶段再查，那时候相机可能已经变了。
                    data.view = camera.GetViewMatrix();
                    data.projection = camera.GetProjectionMatrix();
                    data.depthSize = new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height);

                    // ── 告诉引擎：我要读这张深度图 ──
                    // 引擎会自动在"写深度的那一步"和"这一步"之间加同步，
                    // 保证深度写完了我才开始读，不会读到半成品。
                    builder.UseTexture(depth, AccessFlags.Read);

                    // ── 声明颜色附件：我要往"相机当前颜色图"上写 ──
                    // data.color = resources.activeColorTexture，即相机此刻正在渲染的主画面，
                    //   到这一步时里面已经有天空盒 + 不透明物体，但还没有透明物和雾。
                    // 0 = 第 0 个颜色槽（主画面）。一个 Pass 可以有多张颜色输出（MRT），
                    //   全屏雾这种后效只用 0 号槽。
                    // 【必须 ReadWrite，不能 Write 也不能 Read】
                    //   - 雾是"混合"不是"覆盖"：最终色 = lerp(原色, 雾色, 雾浓度)，
                    //     必须能读到原有颜色做 lerp 的第一项。
                    //   - 写成 Write：引擎可能先把图清空 → 底下啥都没有 → 混合后只剩雾色（黑屏/全雾）。
                    //   - 写成 Read：不允许作为渲染目标写 → 直接报错。
                    // ReadWrite保留颜色目标，现有HeightFog材质的alpha混合才能读取目标原色。
                    builder.SetRenderAttachment(data.color, 0, AccessFlags.ReadWrite);

                    // ── 执行回调 ──
                    // static 是为了不捕获外部变量，避免每帧产生 GC。
                    // 到这一步才真正拿到纹理，才能开始画。
                    builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
                    {
                        // 到这一步，句柄才真正指向 GPU 上的纹理。
                        // TextureHandle只在执行回调中解析；URP管理纹理的分配和生命周期。
                        RTHandle depthTexture = pass.depth;

                        // 不同平台 / 不同目标，Y 轴朝向可能不一样，问一下引擎要不要翻。
                        // 千万别写死，否则换个平台画面就上下颠倒。
                        bool flippedProjection = pass.cameraData.IsRenderTargetProjectionMatrixFlipped(depthTexture);
                        // Unity 的投影矩阵不能直接用，要转成显卡真正吃的格式。
                        Matrix4x4 gpuProjection = GL.GetGPUProjectionMatrix(pass.projection, flippedProjection);

                        // 深度图和颜色目标的 UV 原点可能不一样（一个 Y 朝上一个朝下），
                        // 不一样就得翻转 UV，否则采样位置对不上，雾会出现在错误的地方。
                        bool flipUV = context.GetTextureUVOrigin(in pass.depth) != context.GetTextureUVOrigin(in pass.color);

                        MaterialPropertyBlock properties = pass.properties;
                        // 先清空！这个块是复用的，不清会带上一次相机的属性。
                        properties.Clear();
                        // 场景参数只覆盖本次绘制，材质仍保留自己的默认值与诊断模式。
                        if (pass.controller != null) pass.controller.ApplyTo(properties);
                        // R3第二步新增：沿用同一属性块传递雾盒矩阵。
                        if (pass.volume != null) pass.volume.ApplyTo(properties);
                        properties.SetTexture(DepthId, depthTexture);

                        // 把"屏幕坐标 + 深度"还原成"世界坐标"的矩阵。
                        // 雾要知道每个像素在世界里的高度，就靠它反算。
                        // 乘法顺序必须是 投影 × 视图，反了结果全错。
                        properties.SetMatrix(InvViewProjectionId, (gpuProjection * pass.view).inverse);
                        if (pass.volume != null)
                        {
                            // R3第二步新增：保留相机旋转与投影，只去掉世界平移。
                            Matrix4x4 relativeView = pass.view;
                            relativeView.SetColumn(3, new Vector4(0, 0, 0, 1));
                            properties.SetMatrix(LocalRelativeInvId, (gpuProjection * relativeView).inverse);
                        }

                        // 把"世界坐标"转成"相机坐标"的矩阵。
                        // 转换后 -z 就是物体到相机的真实距离，雾按这个距离算浓度。
                        properties.SetMatrix(ViewId, pass.view);

                        // 相机在世界里的位置，也就是视线的起点。
                        // 直接从视图矩阵的逆里取平移列，比查 transform.position 省事，
                        // 而且和上面的矩阵是同一时刻的，不会对不上。
                        properties.SetVector(CameraPositionId, pass.view.inverse.GetColumn(3));

                        // 深度图有多宽多高，打包成 (1/宽, 1/高, 宽, 高)。
                        // shader 里做像素和 UV 的换算、采样偏移、边界判断都靠它。
                        // 执行阶段已经查不到这些信息了，所以必须在录制阶段就打包带过来。
                        properties.SetVector(DepthSizeId, pass.depthSize);

                        // 深度图和颜色图的上下方向可能不一致，需要翻 UV 才对得上。
                        // 不翻：(1, 1, 0, 0)，UV 不变。
                        // 翻 Y：(1, -1, 0, 1)，UV 变成 (u, 1-v)。横向不变，纵向翻转
                        // 用数值代替 if 分支，GPU 执行更省。
                        properties.SetVector(DepthScaleBiasId,
                            flipUV ? new Vector4(1, -1, 0, 1) : new Vector4(1, 1, 0, 0));

                        // ─────────────────────────────────────────────────────────────
                        // 【画一个覆盖全屏的大三角】—— 这一步才真正让 GPU 开始干活。
                        //
                        // 为什么画三角形：
                        //   GPU 只会把"被三角形覆盖的像素"送去跑片元着色器。
                        //   想对屏幕每个像素跑雾计算，就必须先用一个三角形盖满屏幕。
                        //
                        // 为什么只传顶点数（3），不传坐标：
                        //   三个顶点的位置不在 C# 里，也不在顶点缓冲里，
                        //   而是由 shader 的顶点着色器用 SV_VertexID 现算：
                        //     id=0 → 左下角
                        //     id=1 → 右边很远（屏幕外）
                        //     id=2 → 上边很远（屏幕外）
                        //   连成一个大三角，超出屏幕的部分由 GPU 自动裁掉，
                        //   剩余部分恰好铺满全屏。
                        //   好处：不需要顶点缓冲、不需要索引缓冲，CPU 一个坐标都不用传。
                        //
                        // 为什么不画方片（两个三角）：
                        //   方片需要 4~6 个顶点，中间还有一条对角线接缝；
                        //   一个大三角只要 3 个顶点，没有内部接缝，最省。
                        //
                        // 参数含义：
                        //   Matrix4x4.identity   → 顶点不做额外变换（位置全由顶点着色器负责）
                        //   pass.material        → 用哪个材质（里面是雾的 shader）
                        //   0                    → 用材质的第 0 个 Pass
                        //   MeshTopology.Triangles → 顶点连成三角形
                        //   3                    → 顶点数：3
                        //   1                    → 实例数：画 1 份
                        //   properties           → 属性盒子（深度图、矩阵、尺寸……都在里面）
                        //
                        // ── 触发绘制：让 GPU 调 shader ──────────────────────────────
                        // 这一句不是"立刻执行 shader"，而是往命令缓冲里记一条绘制命令。
                        // 命令提交给 GPU 后才会真正跑：读材质 → 调 Vert 3 次 → 光栅化 → 调 Frag 每个像素一次。
                        // 逻辑上它是 shader 执行的入口——没这一句，Vert/Frag 一次都不会跑。
                        // 上面的 properties 必须先填好，因为命令提交后 shader 会读它。
                        // 参数：单位矩阵（位置不靠变换）/ 材质 / 第 0 个 Pass / 三角形 / 3 顶点 / 1 实例 / 属性盒子
                        context.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 0,
                            MeshTopology.Triangles, 3, 1, properties);
                    });
                }
            }
        }
    }
}