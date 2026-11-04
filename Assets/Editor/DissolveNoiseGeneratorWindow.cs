using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 编辑器窗口：按参数生成一张可平铺的灰度噪声 PNG。
/// 用途：给 S3/S4 溶解 Shader 提供 _NoiseMap，让每个像素有不同的噪声值，
/// 这样溶解时才会“一块一块消失”，而不是整个模型一起消失。
/// 每次生成都存新文件，不覆盖旧图，方便对比不同参数的效果。
/// </summary>
public class DissolveNoiseGeneratorWindow : EditorWindow
{
    // 输出图的分辨率：128 / 256 / 512。
    // 越大细节越多，但文件也越大。做溶解一般 256 或 512 够用。
    [SerializeField] private int resolution = 256;

    // 随机种子。
    // 同一个种子 + 同一组参数 = 同一张图。
    // 想换图案就改种子；想复现之前满意的图，就把种子记下来。
    [SerializeField] private int seed = 20261018;

    // 第一层噪声的格子数。
    // 可以理解成“最粗糙的那层图案有多少块”。
    // 越大，基础图案越细碎，溶解出来的块越小。
    [SerializeField] private int cells = 8;

    // 叠加的噪声层数。
    // 每多一层，频率翻倍、权重减半。
    // 层数越多，细节越丰富，边缘越自然；但计算也越慢。
    [SerializeField] private int layers = 3;

    // 菜单入口：Tools → Shader Learning → Generate Dissolve Noise。
    [MenuItem("Tools/Shader Learning/Generate Dissolve Noise")]
    private static void Open()
    {
        GetWindow<DissolveNoiseGeneratorWindow>("消融噪声生成");
    }

    // 画窗口界面：四个参数 + 提示文字 + 生成按钮。
    private void OnGUI()
    {
        // 分辨率：下拉选择 128 / 256 / 512。
        resolution = EditorGUILayout.IntPopup("分辨率", resolution, new[] { "128", "256", "512" }, new[] { 128, 256, 512 });

        // 随机种子：输入框，随便填整数。
        seed = EditorGUILayout.IntField("随机种子", seed);

        // 基础网格：滑条 2~32。
        cells = EditorGUILayout.IntSlider("基础网格", cells, 2, 32);

        // 细节层数：滑条 1~4。
        layers = EditorGUILayout.IntSlider("细节层数", layers, 1, 4);

        // 提示：告诉用户生成后要手动拖到材质上。
        EditorGUILayout.HelpBox("每次生成一张新图片，保留已有材质。生成后将图片拖到材质的Noise Map。", MessageType.Info);

        // 点击按钮执行生成。
        if (GUILayout.Button("生成新的噪声图")) Generate();
    }

    /// <summary>
    /// 生成流程：
    /// 1. 调纯计算类算出灰度数组
    /// 2. 灰度数组转成 Color32 像素
    /// 3. 生成不重复的文件路径
    /// 4. 创建临时 Texture2D，填像素，编码成 PNG 写文件
    /// 5. 设置导入参数（sRGB关、不压缩、Repeat、Bilinear、Mipmap）
    /// 6. 在 Project 窗口选中并 Ping 这张图
    /// </summary>
    private void Generate()
    {
        // 第一步：调用 DissolveNoiseData.Generate 算出每个像素的灰度值。
        // 返回值是 byte[]，每个元素 0~255，长度 = resolution × resolution。
        byte[] grayscale = DissolveNoiseData.Generate(resolution, seed, cells, layers);

        // 第二步：把 byte[] 灰度值转成 Color32[]。
        // 每个灰度值 gray 填成 (gray, gray, gray, 255)：
        //   R = G = B = gray，所以是灰度图；
        //   A = 255，完全不透明。
        var pixels = new Color32[grayscale.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            byte gray = grayscale[i];
            pixels[i] = new Color32(gray, gray, gray, 255);
        }

        // 第三步：生成文件路径。
        // GenerateUniqueAssetPath 会检查路径是否已存在：
        //   如果 LearningNoise_20261018.png 已存在，会自动改成 ... 1.png、... 2.png。
        // 这样每次生成都是新文件，不会覆盖之前调好的图。
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/ShaderLearning/Textures/LearningNoise_" + seed + ".png");

        // 第四步：创建临时 Texture2D，填像素，编码成 PNG 写入磁盘。
        // 参数说明：
        //   resolution, resolution：宽高
        //   TextureFormat.RGB24：24位RGB，无Alpha，因为我们不需要透明
        //   false：不生成Mipmap（这里只是临时贴图，用来编码PNG）
        //   true：线性空间创建（避免gamma影响）
        var texture = new Texture2D(resolution, resolution, TextureFormat.RGB24, false, true);
        try
        {
            texture.SetPixels32(pixels);        // 填入像素
            texture.Apply(false, false);         // 应用像素改动
            File.WriteAllBytes(path, texture.EncodeToPNG()); // 编码成PNG字节并写文件
        }
        finally
        {
            // 无论成功失败，临时贴图都要销毁，避免内存泄漏。
            DestroyImmediate(texture);
        }

        // 第五步：导入刚写好的 PNG，并设置导入参数。
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);

        // sRGBTexture = false：
        //   这张图是"数据"，不是"颜色"。
        //   关掉 sRGB，采样时读到的就是原始灰度值，不会被gamma曲线改变。
        //   如果不关，0.5 的灰度可能在采样后变成 0.2 左右，溶解阈值就全乱了。
        importer.sRGBTexture = false;

        // Uncompressed：不压缩。
        //   压缩会改变灰度值，导致噪声分布不均匀，溶解效果变差。
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // Repeat：可平铺。
        //   配合 S3/S4 的 _NoiseMap_ST Tiling，UV超过1时能无缝重复，不出现接缝。
        importer.wrapMode = TextureWrapMode.Repeat;

        // Bilinear：双线性过滤。
        //   采样时在纹素之间平滑插值，避免溶解边缘出现方块感。
        importer.filterMode = FilterMode.Bilinear;

        // mipmapEnabled = true：开Mipmap。
        //   模型离远时自动用低分辨率层级，避免噪声闪烁。
        importer.mipmapEnabled = true;

        // maxTextureSize：限制最大尺寸，和生成的分辨率一致。
        importer.maxTextureSize = resolution;

        // 保存并重新导入，让设置生效。
        importer.SaveAndReimport();

        // 第六步：在 Project 窗口选中并 Ping 这张图，方便用户找到。
        Selection.activeObject = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        EditorGUIUtility.PingObject(Selection.activeObject);

        // 打日志，记录这次用了什么参数。
        Debug.Log("已生成消融噪声：" + path + "；种子=" + seed + "，网格=" + cells + "，层数=" + layers);
    }
}

/// <summary>
/// 纯计算类：不依赖Unity界面，只负责把参数变成灰度数组。
/// 拆出来是为了方便单独测试（比如检查种子复现、边界平铺、灰度范围）。
/// </summary>
internal static class DissolveNoiseData
{
    /// <summary>
    /// 生成 size×size 的灰度数组。
    /// 算法：多层随机网格叠加（fBm，分形布朗运动）。
    ///   第0层：cells×cells 的随机网格，权重 1
    ///   第1层：(cells×2)×(cells×2) 的随机网格，权重 0.5
    ///   第2层：(cells×4)×(cells×4) 的随机网格，权重 0.25
    ///   ...
    /// 低频层决定大块图案，高频层叠加细节，最后归一化到 0~255。
    /// </summary>
    internal static byte[] Generate(int size, int seed, int cells, int layers)
    {
        // 用固定种子创建随机数生成器。
        // 必须是 System.Random 而不是 UnityEngine.Random：
        //   System.Random 是确定性的，同种子同平台结果完全一样；
        //   UnityEngine.Random 是全局状态，可能被其他代码影响。
        var random = new System.Random(seed);

        // 存储每一层的随机网格。
        var grids = new List<double[,]>();

        // weightSum 用于最后归一化；weight 是当前层的权重。
        double weightSum = 0;
        double weight = 1;

        // 逐层生成随机网格。
        for (int layer = 0; layer < layers; layer++)
        {
            // 每层格子数翻倍：cells, cells×2, cells×4...
            int count = cells << layer;   // << layer 等价于 × 2^layer

            // 创建 count×count 的网格，每个格子填一个 0~1 的随机数。
            var grid = new double[count, count];
            for (int y = 0; y < count; y++)
                for (int x = 0; x < count; x++)
                    grid[x, y] = random.NextDouble();

            grids.Add(grid);

            // 累计权重：第0层1，第1层0.5，第2层0.25...
            weightSum += weight;
            weight *= 0.5;
        }

        // 对输出图的每个像素，叠加各层采样值，归一化到 0~255。
        var pixels = new byte[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                double value = 0;
                weight = 1;

                // 对每一层：用像素坐标换算成 0~1 的 UV，去这层网格采样，乘权重累加。
                foreach (double[,] grid in grids)
                {
                    // (double)x / size：把像素坐标 x 映射到 0~1 的 UV。
                    value += SamplePeriodic(grid, (double)x / size, (double)y / size) * weight;
                    weight *= 0.5;
                }

                // 除以 weightSum 归一化回 0~1，再乘 255 转成 byte。
                // Math.Round 四舍五入到整数。
                pixels[y * size + x] = (byte)Math.Round(value / weightSum * 255);
            }
        }
        return pixels;
    }

    /// <summary>
    /// 在网格上按 UV 采样，返回 0~1 的值。
    /// 关键点：
    ///   1. UV 换算成网格坐标
    ///   2. 用 smoothstep 平滑格内小数，避免硬折线
    ///   3. 用 % count 做周期包裹，保证左右上下可无缝平铺
    ///   4. 双线性插值，让格子之间过渡平滑
    /// </summary>
    internal static double SamplePeriodic(double[,] grid, double u, double v)
    {
        // 网格的格子数（正方形网格，宽高相同）。
        int count = grid.GetLength(0);

        // UV（0~1）换算成网格坐标。
        // 比如 UV=0.5，count=8 → 网格坐标 4.0。
        double x = u * count;
        double y = v * count;

        // 取左下角格子的整数索引，和格内的小数部分。
        // 比如 x=4.3 → ix=4，tx=0.3，表示在 x0=4 这个格子里偏 0.3。
        int ix = (int)Math.Floor(x);
        int iy = (int)Math.Floor(y);
        double tx = x - ix;
        double ty = y - iy;

        // smoothstep 平滑：t*t*(3-2t)。
        // 把线性的 0~1 小数变成平滑曲线：
        //   0 → 0，0.5 → 0.5，1 → 1，但两端变化慢、中间变化快。
        // 这样格子边界处不会出现硬折线，图案更自然。
        tx = tx * tx * (3 - 2 * tx);
        ty = ty * ty * (3 - 2 * ty);

        // 周期包裹：% count。
        // 当 ix 或 iy 超出 0~count-1 时，取模绕回 0~count-1。
        // 比如 count=8，ix=8 → x0=0；x1=(0+1)%8=1。
        // 这相当于把网格当成一个"环面"：右边接左边，上边接下边。
        // 所以生成的图左右、上下能无缝拼接，配合 Repeat 模式可平铺。
        int x0 = ix % count;
        int y0 = iy % count;
        int x1 = (x0 + 1) % count;
        int y1 = (y0 + 1) % count;

        // 双线性插值：
        // 先取四个角的值，横向插上下两条边，再纵向插两者。
        // 这样格子里任意位置的值都是四个角的平滑混合，没有方块感。
        double top = grid[x0, y0] * (1 - tx) + grid[x1, y0] * tx;  // 下边两个角插值
        double bottom = grid[x0, y1] * (1 - tx) + grid[x1, y1] * tx;  // 上边两个角插值
        return top * (1 - ty) + bottom * ty;                            // 再纵向插值
    }
}