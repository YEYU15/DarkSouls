using UnityEngine;

namespace DarkSouls.Rendering
{
    /// <summary>
    /// R3第一步新增：用Transform定义局部雾盒范围；第三步已接入实际雾，并保留边界和路径诊断。
    /// 设计意图：让关卡/美术直接通过拖拽 Transform（位置、旋转、缩放）来调整雾的作用范围，
    /// 后续接入真正的雾渲染时，再把盒信息传给 Shader 使用。
    /// </summary>
    // R3第二步新增：现已提供可选路径诊断参数；第一步Gizmos讲解保留如下。
    [ExecuteAlways]
    [DisallowMultipleComponent] // 同一 GameObject 上只允许挂一个：雾盒范围由自身 Transform 唯一确定，挂多个会歧义。
    [AddComponentMenu("DarkSouls/Rendering/Local Fog Volume")] // 在 Add Component 菜单中归类到 DarkSouls/Rendering。
    public sealed class LocalFogVolume : MonoBehaviour // sealed：功能封闭的叶子组件，禁止派生改动行为。
    {
        /// <summary>R3第二步新增：本批只支持一个启用的局部雾盒，供诊断Feature读取。</summary>
        public static LocalFogVolume Active { get; private set; }

        /// <summary>R3第三步新增：控制盒内实际雾绘制；路径诊断单独由showPathLength控制。</summary>
        [Header("局部雾")]
        [InspectorName("启用局部雾")]
        public bool enableFog = true;

        /// <summary>R3第三步新增：与原场景混合的基础雾色，按普通材质Color约定传入。</summary>
        [InspectorName("雾色")]
        [ColorUsage(false)]
        public Color fogColor = new Color(0.30f, 0.36f, 0.42f, 1f);

        /// <summary>R3第三步新增：参考世界高度处的每米密度，零密度不改变原画面。</summary>
        [InspectorName("参考高度处密度（每米）")]
        [Range(0f, 0.5f)]
        public float baseDensity = 0.08f;

        /// <summary>R3第三步新增：密度降低到1/e所需升高的米数，沿用R2指数高度模型。</summary>
        [InspectorName("衰减高度（米）")]
        [Min(0.01f)]
        public float falloff = 4f;

        /// <summary>R3第三步新增：密度曲线的参考世界高度；盒子边界仍由Transform控制。</summary>
        [InspectorName("参考世界高度")]
        public float groundY;

        /// <summary>R3第三步新增：指定太阳方向光；留空使用场景太阳，与R2相同。</summary>
        [InspectorName("太阳方向光（留空使用场景太阳）")]
        public Light sun;

        /// <summary>R3第三步新增：太阳方向雾色增亮程度，零值关闭方向增亮。</summary>
        [InspectorName("太阳散射强度")]
        [Range(0f, 2f)]
        public float sunScatteringStrength = 0.5f;

        /// <summary>R3第三步新增：正式局部雾Shader中的基础雾色。</summary>
        private static readonly int FogColorId = Shader.PropertyToID("_FogColor");
        /// <summary>R3第三步新增：正式局部雾Shader中的参考密度。</summary>
        private static readonly int DensityId = Shader.PropertyToID("_BaseDensity");
        /// <summary>R3第三步新增：正式局部雾Shader中的高度衰减尺度。</summary>
        private static readonly int FalloffId = Shader.PropertyToID("_Falloff");
        /// <summary>R3第三步新增：正式局部雾Shader中的参考世界高度。</summary>
        private static readonly int GroundYId = Shader.PropertyToID("_GroundY");


        /// <summary>R3第二步新增：开启时用灰度覆盖画面查看盒内路径长度，关闭后继续显示原场景。</summary>
        [InspectorName("显示盒内路径长度诊断")]
        public bool showPathLength;

        /// <summary>R3第二步新增：路径长度达到此米数时显示白色，较短路径按比例显示灰色。</summary>
        [InspectorName("诊断白色对应距离（米）")]
        [Min(0.01f)]
        public float whiteDistance = 10f;

        /// <summary>R3第二步新增：Shader中的世界到单位雾盒局部空间矩阵。</summary>
        private static readonly int WorldToLocalId = Shader.PropertyToID("_LocalFogWorldToLocal");
        /// <summary>R3第二步新增：Shader中的灰度显示距离标尺。</summary>
        private static readonly int WhiteDistanceId = Shader.PropertyToID("_LocalFogWhiteDistance");

        /// <summary>R3第二步新增：启用时登记诊断物件，Prefab编辑预览不接管场景。</summary>
        private void OnEnable()
        {
#if UNITY_EDITOR
            if (UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(gameObject) != null) return;
#endif
            if (Active != null && Active != this)
            {
                Debug.LogWarning("当前阶段只支持一个启用的LocalFogVolume，第二个组件已停用。", this);
                enabled = false;
                return;
            }
            Active = this;
        }

        /// <summary>R3第二步新增：停用或卸载物件时解除登记，诊断Feature随之停止绘制。</summary>
        private void OnDisable()
        {
            if (Active == this) Active = null;
        }

        /// <summary>
        /// R3第二步新增：把本雾盒的参数写进MaterialPropertyBlock，供诊断和实际雾Shader读取；不修改共享材质。
        /// </summary>
        /// <remarks>
        /// 第二步诊断写入两项，第三步另追加实际雾参数：
        /// 1) _LocalFogWorldToLocal：世界→盒局部矩阵。Shader用它把像素的世界坐标转到盒局部空间，判断是否在盒内（|local.xyz| ≤ 0.5）。
        /// 2) _LocalFogWhiteDistance：灰度标尺（分母）。Shader用它把"盒内路径长度"归一化成灰度：saturate(pathLength / whiteDistance)。调大整体变暗，调小整体变亮。
        ///
        /// pathLength（盒内路径长度）说明：
        ///   指视线从相机射入，在雾盒内部穿过的实际距离（单位：米）。
        ///   即"射线进入盒子的点"到"射线离开盒子的点"之间的线段长度；射线没穿过盒子则为0。
        ///   它由Shader用上面传入的矩阵，在盒局部空间里做"射线 vs 正方体[-0.5,0.5]³"求交算出，
        ///   是雾渲染决定"该像素叠多少雾"的核心几何量。
        ///   本诊断不做真正的雾，只把pathLength直接映射成灰度显示，用来肉眼验证矩阵变换和盒边界判断是否正确。
        /// </remarks>
        // R3第二步新增：绘制执行时传入当前盒变换与灰度标尺，不修改共享材质。
        public void ApplyTo(MaterialPropertyBlock properties)
        {
            properties.SetMatrix(WorldToLocalId, transform.worldToLocalMatrix);
            properties.SetFloat(WhiteDistanceId, Mathf.Max(whiteDistance, 0.01f));
            // R3第三步新增：实际雾与诊断复用此属性块，不直接改材质资产。
            properties.SetColor(FogColorId, fogColor);
            properties.SetFloat(DensityId, Mathf.Max(0f, baseDensity));
            properties.SetFloat(FalloffId, Mathf.Max(0.01f, falloff));
            properties.SetFloat(GroundYId, groundY);
            HeightFogController.ApplySunProperties(properties, sun, sunScatteringStrength);
        }

        /// <summary>
        /// R3第一步新增：Unity绘制Scene视图辅助线时，将局部单位盒变换到世界空间。
        /// 说明：OnDrawGizmos 是编辑器回调，仅在 Scene 视图重绘（或 Game 视图开启 Gizmos）时调用，
        /// 属于纯调试/预览用途，不参与正式运行时逻辑。
        /// 与 OnDrawGizmosSelected 的区别：未选中物体时也会绘制，便于一眼看清场景里所有雾盒范围。
        /// </summary>
        private void OnDrawGizmos()
        {
            // 组件被禁用或 GameObject 处于非激活状态时不绘制，避免"看不见的物件还在画框"造成误解。
            if (!isActiveAndEnabled) return;

            // Gizmos.matrix / Gizmos.color 都是 static 全局状态，场景内所有脚本共享同一份。
            // 若本组件修改后不还原，会影响其他组件的辅助线绘制（位置跑偏、颜色被覆盖），
            // 因此先保存原值，绘制结束后恢复。
            Matrix4x4 previousMatrix = Gizmos.matrix;
            Color previousColor = Gizmos.color;

            // 使用 try/finally 保证即使绘制过程中抛异常，全局 Gizmos 状态也一定会被还原。
            try
            {
                // 局部盒中心为原点，三轴范围都是[-0.5,0.5]。
                // 矩阵包含物件的位置、旋转和缩放，移动或旋转后边界仍与物件一致。
                // 之所以用矩阵而不是 DrawWireCube(transform.position, transform.lossyScale)：
                // 后者只能表达位置和轴对齐尺寸，会丢失旋转，无法让盒子与物件朝向严格一致。
                Gizmos.matrix = transform.localToWorldMatrix;

                // 青色、不透明，便于在场景中清晰区分雾盒边界。
                Gizmos.color = new Color(0.2f, 0.85f, 1f, 1f);

                // 在当前 Gizmos.matrix 定义的局部空间里，绘制中心为原点、边长为 1 的线框立方体；
                // 经矩阵变换后，世界空间中的盒子尺寸由 Transform 的缩放撑开（如 scale=10 即为 10×10×10）。
                Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            }
            finally
            {
                // Gizmos状态由其他组件共享；本物件绘制完成后恢复，避免影响其他辅助线。
                Gizmos.matrix = previousMatrix;
                Gizmos.color = previousColor;
            }
        }
    }
}