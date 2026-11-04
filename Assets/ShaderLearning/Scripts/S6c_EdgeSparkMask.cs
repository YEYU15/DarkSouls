using UnityEngine;

/// <summary>S6c新增：把消融余烬窄带转换成发射遮罩，供原生粒子系统筛选mesh1的出生位置。</summary>
[RequireComponent(typeof(S6b_SurfaceSparks))]
// S6c新增：在默认顺序的S6b完成Start后，再设置本批的发射遮罩。
[DefaultExecutionOrder(100)]
public class S6c_EdgeSparkMask : MonoBehaviour
{
    // S6c新增：整体流程
    //
    // 目标：让火星只从"正在烧的那条边"冒出，而不是全身冒（S6b 是全身）。
    //
    // 1. Start：
    //    从材质读噪声图 + 平铺/偏移 → 在 CPU 端复现 Shader 的 TRANSFORM_TEX，
    //    把每个纹素的噪声值缓存进 noiseValues。
    //
    // 2. RebuildMask（Start 末尾一次 + Update 里进度/宽度变化时）：
    //    用和 Shader 完全相同的规则 noise - threshold 算距离，
    //    把 distance 落在 [0, _EdgeWidth) 的纹素涂白，其余涂黑，
    //    写成 maskTexture（白色=边缘窄带，黑色=其他）。
    //
    // 3. Shape 模块：
    //    shape.texture = maskTexture，粒子系统每次在表面取点后查这张图，
    //    白（>0.5）允许生成，黑（<=0.5）丢弃 —— 只沿边缘冒火星。
    //
    // 4. 提高 rateOverTime：
    //    大部分候选点会被黑色丢弃，加大尝试速率，实际冒出量才够看。
    //
    // 关键：Shader 和本脚本必须用同一张噪声图、同一套 UV 变换、同一个阈值，
    //       两边算出的"边缘"才会重合，火星位置才能和画面上的消融边界对齐。
    //       任何一项不同步 → 火星从"已烧掉"或"还没烧到"的地方冒，一眼假。
    /// <summary>S6c新增：与S6b共用的统一消融组件，提供当前进度。</summary>
    [SerializeField]
    private S5c2_DissolveGroup dissolveGroup = null;

    /// <summary>S6c新增：mesh1实际使用的材质，启动时读取噪声及UV平铺偏移，运行时读取边缘宽度。</summary>
    [SerializeField]
    private Material sourceMaterial = null;

    /// <summary>S6c新增：S6a在Awake创建的粒子系统，S6b继续负责表面绑定和发射开关。</summary>
    private ParticleSystem particles;

    /// <summary>S6c新增：仅在Play期间存在的黑白发射遮罩，白色允许生成，黑色丢弃候选粒子。</summary>
    private Texture2D maskTexture;

    /// <summary>S6c新增：启动时按材质UV变换采样的噪声值，进度变化时复用。</summary>
    private float[] noiseValues;

    /// <summary>S6c新增：反复写入遮罩的颜色数组，避免每次调整进度都创建数组。</summary>
    private Color32[] maskPixels;

    /// <summary>S6c新增：上一次生成遮罩的进度，相同进度不重复生成。</summary>
    private float previousAmount = -1f;

    /// <summary>S6c新增：上一次生成遮罩的边缘宽度，修改宽度后重新生成。</summary>
    private float previousWidth = -1f;

    // S6c新增：S6a已经创建粒子系统，S6b已经绑定mesh1；现在创建用来筛选出生位置的贴图。
    private void Start()
    {
        // 拿到S6a创建、S6b已配置过表面的粒子系统。
        particles = GetComponent<ParticleSystem>();

        // 从材质读噪声图，保证和Shader用同一张图。
        var noise = (Texture2D)sourceMaterial.GetTexture("_NoiseMap");

        // 读噪声图的平铺（Tiling），和Shader里 TRANSFORM_TEX 的 scale 一致。
        Vector2 scale = sourceMaterial.GetTextureScale("_NoiseMap");

        // 读噪声图的偏移（Offset），和Shader里 TRANSFORM_TEX 的 offset 一致。
        Vector2 offset = sourceMaterial.GetTextureOffset("_NoiseMap");

        // 遮罩宽度直接取噪声图宽度，一个纹素对应一个像素。
        int width = noise.width;

        // 遮罩高度直接取噪声图高度，一个纹素对应一个像素。
        int height = noise.height;

        // 缓存每个纹素的噪声值：Start 里算一次，之后重建遮罩只做减法，不再反复读图。
        noiseValues = new float[width * height];

        // 遮罩像素数组：长度与纹素数相同，只 new 一次、反复覆写，避免每次拖进度都分配内存触发 GC。
        maskPixels = new Color32[noiseValues.Length];

        // 新建一张运行时黑白遮罩贴图，五个参数逐个说明：
        //   width/height             → 和噪声图一样大，一个纹素对应一个像素，不丢边缘细节
        //   TextureFormat.RGBA32     → 每像素 RGBA 四通道各 8 位；遮罩只要黑白，但 RGBA32 兼容性最好，不冒格式不支持的风险
        //   false（mipChain）        → 不生成 mipmap 缩小版；粒子系统用 Point 精确采样只读原图，缩小版没人用还多占 1/3 内存，且会把窄带边缘平均糊掉
        //   true（linear）           → 像素值按线性数据存，不做 sRGB→Linear 转换；遮罩是 0/255 的逻辑数据不是颜色，原样存读阈值才不会歪
        maskTexture = new Texture2D(width, height, TextureFormat.RGBA32, false, true);

        // 给运行时贴图起个名字，方便在Frame Debugger/Profiler里辨认。
        maskTexture.name = "S6c Runtime Edge Mask";

        // Repeat：和Shader里噪声的wrap模式一致，边缘才不会出现接缝；Point：纹素级采样，不插值糊边。
        maskTexture.wrapMode = TextureWrapMode.Repeat;

        // Point：不插值，保证窄带边缘锐利，不会被采样糊掉。
        maskTexture.filterMode = FilterMode.Point;

        // S6c新增：遮罩使用网格原始UV；先把材质的噪声UV变换算进每个遮罩纹素。
        // 这里在CPU端复现 TRANSFORM_TEX 的 u*scale+offset，保证遮罩和Shader查的是同一个噪声位置。
        for (int y = 0; y < height; y++)
        {
            // 逐列遍历每个纹素。
            for (int x = 0; x < width; x++)
            {
                // 纹素中心归一化到[0,1]，再乘scale加offset，复现Shader的TRANSFORM_TEX。
                float u = (x + 0.5f) / width * scale.x + offset.x;

                // 同上，算V方向的变换后UV。
                float v = (y + 0.5f) / height * scale.y + offset.y;

                // 按变换后UV去噪声图取红色通道，存进一维数组（y*width+x 是行优先索引）。
                noiseValues[y * width + x] = noise.GetPixelBilinear(u, v).r;
            }
        }

        // S6c新增：shape 是粒子系统的"出生地模块"，只管一件事——粒子从哪冒、朝哪冒。
        //   S6a：Cone 圆锥 → 从节点前方圆锥口喷
        //   S6b：SkinnedMeshRenderer + Triangle → 从整个 mesh1 表面均匀撒点
        //   S6c：保留 S6b 的蒙皮表面，再挂一张遮罩 → 只从遮罩白色区域（消融边缘）冒
        //
        // 下面这一组参数就是"怎么用这张遮罩"的规则，粒子系统内部每生成一个候选点都会执行：
        //   取候选点的 UV（textureUVChannel 指定第0套）
        //   → 查 shape.texture 这张遮罩
        //   → 读红色通道（textureClipChannel）
        //   → 和 0.5 比较（textureClipThreshold）
        //   → 白(>0.5)保留生成，黑(<=0.5)丢弃
        // 注意：这里只是"设规则"，真正的查图/比较发生在粒子系统内部，C# 看不到。
        //
        // 另外：particles.shape 返回的是 struct 包装，直接改 particles.shape.xxx 不生效，
        // 所以必须先 var shape = particles.shape 拿引用，再改 shape.xxx 才会写回粒子系统。
        // 拿到Shape模块，下面配置"用遮罩筛出生点"。
        var shape = particles.shape;
        // 用网格第0套UV去查遮罩，和Shader里用TEXCOORD0对得上。
        shape.textureUVChannel = 0;
        // 用遮罩的红色通道做裁剪：红 > 0.5 允许生成，红 <= 0.5 丢弃。
        shape.textureClipChannel = ParticleSystemShapeTextureChannel.Red;
        // 0.5是分界线：遮罩只写0或255，所以0.5等价于"白通过、黑丢弃"。
        shape.textureClipThreshold = 0.5f;
        // 关闭双线性过滤：和 maskTexture.filterMode = Point 保持一致，避免采样糊掉窄带。
        shape.textureBilinearFiltering = false;
        // 遮罩只筛出生位置，不用它给粒子上色，否则会污染S6a的渐变。
        shape.textureColorAffectsParticles = false;
        // 遮罩只筛出生位置，不用它改粒子Alpha，否则淡出效果会被覆盖。
        shape.textureAlphaAffectsParticles = false;

        // 拿到发射模块，下面提高候选点速率。
        var emission = particles.emission;

        // 多数候选点会被黑色遮罩丢弃，提高尝试速率；实际生成数量仍受白色面积和80颗上限影响。
        emission.rateOverTime = 160f;

        // 立即按当前进度和边缘宽度生成第一版遮罩，避免前几帧没有遮罩导致全身冒火星。
        RebuildMask(dissolveGroup.DissolveAmount, sourceMaterial.GetFloat("_EdgeWidth"));
    }

    // S6c新增：直接读取滑动条保存的进度，不依赖S5c2与S6b的Update调用顺序。
    private void Update()
    {
        // 读当前消融进度（0=没烧，1=烧完）。
        float amount = dissolveGroup.DissolveAmount;

        // 读当前边缘宽度，改宽度需要重建遮罩。
        float width = sourceMaterial.GetFloat("_EdgeWidth");

        // 进度和宽度都没变，跳过重建：避免每帧重写贴图，省CPU。
        if (amount == previousAmount && width == previousWidth)
            return;

        // 有变化才重建遮罩。
        RebuildMask(amount, width);
    }

    // S6c新增：Update调用本方法，把和Shader相同的噪声差值转换成黑白图，再交给Shape。
    private void RebuildMask(float amount, float width)
    {
        // 和Shader里完全相同的阈值映射，保证"边缘位置"两边算出来一致。
        float threshold = Mathf.Lerp(-0.01f, 1.01f, amount);

        // S6c新增：ponytail: 仅在进度或宽度变化时更新这张小遮罩；当前为纹素级近似，后续需要更高精度时再提高遮罩分辨率。
        for (int i = 0; i < noiseValues.Length; i++)
        {
            // 噪声值减阈值：>=0表示还没烧掉，<0表示已烧掉。
            float distance = noiseValues[i] - threshold;

            // 关键筛选：只保留 distance 落在 [0, width) 的纹素。
            // distance >= 0：还没被消融掉（Shader里 clip 掉的是 < 0 的部分）。
            // distance < width：靠近边缘的窄带，烧得太早的远处不要。
            // 这个区间必须和Shader的边缘定义一致，否则火星会从"已烧掉"或"还没烧到"的地方冒。
            byte value = (byte)(distance >= 0f && distance < width ? 255 : 0);

            // 把白(255)或黑(0)写进遮罩像素数组，Alpha固定255。
            maskPixels[i] = new Color32(value, value, value, 255);
        }

        // 把整块像素数组一次性写回贴图。
        maskTexture.SetPixels32(maskPixels);

        // Apply(false, false) = 不生成mipmap、不标记为可读，运行时更快。
        maskTexture.Apply(false, false);

        // 拿到Shape模块，把新遮罩挂上去。
        var shape = particles.shape;

        // ⭐⭐⭐⭐⭐挂上遮罩：粒子系统下一次取点就会按它筛选。
        shape.texture = maskTexture;

        // 记录本次进度，Update据此判断是否需要重建。
        previousAmount = amount;

        // 记录本次宽度，Update据此判断是否需要重建。
        previousWidth = width;
    }

    // S6c新增：启动前OnEnable还没有遮罩；重新启用时，把已有遮罩接回Shape。
    private void OnEnable()
    {
        // 遮罩可能还没创建（Start之前），只在已有遮罩时才接回。
        if (maskTexture != null)
        {
            // 拿到Shape模块。
            var shape = particles.shape;

            // 把遮罩重新挂回去，恢复筛选。
            shape.texture = maskTexture;
        }
    }

    // S6c新增：停用筛选时移除遮罩，恢复S6b的整个表面发射，便于比较两种出生位置。
    private void OnDisable()
    {
        // 组件可能在Start之前就被停用，此时particles还没拿到。
        if (particles != null)
        {
            // 拿到Shape模块。
            var shape = particles.shape;

            // 摘掉遮罩，恢复S6b的整表面发射。
            shape.texture = null;
        }
    }

    // S6c新增：退出场景时释放运行时创建的贴图，不保存为Project资产。
    private void OnDestroy()
    {
        // 销毁运行时new的Texture2D，避免内存泄漏。
        Destroy(maskTexture);
    }
}