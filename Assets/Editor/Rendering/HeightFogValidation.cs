using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkSouls.Rendering.Editor
{
    /// <summary>建立独立走廊并回读普通相机渲染结果；不调用Camera.Render，也不参与正式运行。</summary>
    public static class HeightFogValidation
    {
        /// <summary>验证输出放在工程外部资源目录，不让截图成为场景烘焙数据。</summary>
        private static string OutputDirectory => Path.GetFullPath(".workbuddy/validation/heightfog");

        /// <summary>BeginCapture之后真正完成的Game相机帧数，防止把旧RT当成新结果。</summary>
        private static int s_RenderedFrames;

        /// <summary>保存一次GPU回读和CPU射线检查的结果，距离与高度误差使用米。</summary>
        [Serializable]
        public sealed class Result
        {
            /// <summary>本次检查的名称。</summary>
            public string label;
            /// <summary>实际使用的图形API。</summary>
            public string device;
            /// <summary>实际回读的是Game相机还是SceneView相机。</summary>
            public string cameraType;
            /// <summary>回读发生时是否正在播放。</summary>
            public bool playing;
            /// <summary>从请求回读到实际回读之间完成的Game相机帧数。</summary>
            public int renderedFrames;
            /// <summary>CPU射线命中几何并参与比较的像素数。</summary>
            public int samples;
            /// <summary>距离或高度的最大绝对误差；非几何模式使用颜色值。</summary>
            public float maxError;
            /// <summary>距离或高度的平均绝对误差。</summary>
            public float meanError;
            /// <summary>输出红通道的最小值。</summary>
            public float minRed = float.MaxValue;
            /// <summary>输出红通道的最大值。</summary>
            public float maxRed = float.MinValue;
        }

        /// <summary>用户从菜单建立可复用的独立场景；发现未保存场景时停止，保留用户改动。</summary>
        [MenuItem("Tools/Rendering/Height Fog/Create Preview Scene")]
        public static void CreatePreviewScene()
        {
            if (SceneManager.GetActiveScene().isDirty)
                throw new InvalidOperationException("请先保存当前场景，再建立高度雾预览场景。");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Scenes/Previews/FogTestCorridor.prefab"));
            PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Rendering/HeightFogController.prefab"));
            var cameraObject = new GameObject("HeightFog Test Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(200, 2.2f, 2);
            camera.fieldOfView = 60;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.09f, 0.14f);
            camera.allowMSAA = false;
            cameraObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
            var light = new GameObject("Preview Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 2;
            light.transform.rotation = Quaternion.Euler(40, -25, 0);
            // R2太阳散射新增：仅为这个独立预览指定场景太阳，控制物件留空时读取它。
            RenderSettings.sun = light;
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.35f, 0.35f);
            EditorSceneManager.SaveScene(scene, "Assets/Scenes/Previews/HeightFogValidation.unity");
            SceneView.lastActiveSceneView?.LookAt(camera.transform.position + camera.transform.forward * 20, camera.transform.rotation, 20);
        }

        /// <summary>给普通Game相机临时设置浮点目标；随后等待编辑器或播放循环自然绘制。</summary>
        public static void BeginCapture()
        {
            var camera = Camera.main;
            if (camera.targetTexture == null)
            {
                var target = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                target.name = "HeightFog Validation Capture";
                target.Create();
                camera.targetTexture = target;
            }
            s_RenderedFrames = 0;
            RenderPipelineManager.endCameraRendering -= OnCameraRendered;
            RenderPipelineManager.endCameraRendering += OnCameraRendered;
            EditorApplication.QueuePlayerLoopUpdate();
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }

        /// <summary>正常URP循环完成目标相机时记录新帧，不手动请求Camera.Render。</summary>
        private static void OnCameraRendered(ScriptableRenderContext context, Camera camera)
        {
            if (camera == Camera.main && camera.targetTexture != null) s_RenderedFrames++;
        }

        /// <summary>回读已经完成的普通相机帧，存图并用物理射线核对深度诊断；应在BeginCapture之后的下一帧调用。</summary>
        public static string Capture(string label, int mode = -1, Camera sourceCamera = null)
        {
            // 显式传入SceneView相机时，由调用方在endCameraRendering回调内回读该帧。
            if (sourceCamera == null && s_RenderedFrames == 0) throw new InvalidOperationException("尚无新相机帧，请等待正常GameView或播放循环绘制。");
            var camera = sourceCamera != null ? sourceCamera : Camera.main;
            var target = camera.targetTexture;
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels();
                var result = new Result { label = label, device = SystemInfo.graphicsDeviceType.ToString(), cameraType = camera.cameraType.ToString(), playing = Application.isPlaying, renderedFrames = sourceCamera != null ? 1 : s_RenderedFrames };
                foreach (var pixel in pixels)
                {
                    if (float.IsNaN(pixel.r) || float.IsInfinity(pixel.r)) throw new InvalidOperationException("GPU输出出现非有限值。");
                    result.minRed = Mathf.Min(result.minRed, pixel.r);
                    result.maxRed = Mathf.Max(result.maxRed, pixel.r);
                }
                Physics.SyncTransforms();
                for (int y = 15; y < target.height; y += 19)
                for (int x = 15; x < target.width; x += 23)
                {
                    float u = (x + 0.5f) / target.width;
                    float v = (y + 0.5f) / target.height;
                    Color actual = pixels[y * target.width + x];
                    float error;
                    if (mode == 4) error = Mathf.Max(Mathf.Abs(actual.r - u), Mathf.Abs(actual.g - v));
                    else if (mode == 8) error = Mathf.Max(actual.r, Mathf.Max(actual.g, actual.b));
                    else if (mode == 10)
                    {
                        var material = AssetDatabase.LoadAssetAtPath<Material>("Assets/Shaders/Fog/HeightFog.mat");
                        Ray ray = camera.ViewportPointToRay(new Vector3(u, v, 0));
                        RaycastHit hit;
                        double distance = material.GetFloat("_MaxDistance");
                        if (Physics.Raycast(ray, out hit, camera.farClipPlane)) distance = Math.Min(distance, Vector3.Distance(camera.transform.position, hit.point));
                        double density = material.GetFloat("_BaseDensity");
                        double falloff = Math.Max(material.GetFloat("_Falloff"), 0.01);
                        double height = camera.transform.position.y - material.GetFloat("_GroundY");
                        double integral = 0;
                        // CPU中点积分独立核对GPU解析公式，不复写Shader的指数差公式。
                        for (int step = 0; step < 256; step++)
                            integral += density * Math.Exp(Math.Min(700, -(height + ray.direction.y * distance * (step + 0.5) / 256) / falloff)) * distance / 256;
                        error = Mathf.Abs(actual.r - (float)(1 - Math.Exp(-integral)));
                    }
                    else if (mode == 2 || mode == 3 || mode == 9)
                    {
                        RaycastHit hit;
                        if (!Physics.Raycast(camera.ViewportPointToRay(new Vector3(u, v, 0)), out hit, camera.farClipPlane)) continue;
                        float expected = mode == 2 ? Mathf.Clamp(hit.point.y, 0, 10) :
                            mode == 3 ? Mathf.Min(Vector3.Distance(camera.transform.position, hit.point), 50) :
                            Mathf.Min(-camera.worldToCameraMatrix.MultiplyPoint(hit.point).z, 50);
                        error = Mathf.Abs(actual.r * (mode == 2 ? 10 : 50) - expected);
                    }
                    else continue;
                    result.samples++;
                    result.maxError = Mathf.Max(result.maxError, error);
                    result.meanError += error;
                }
                if (result.samples > 0) result.meanError /= result.samples;
                Directory.CreateDirectory(OutputDirectory);
                File.WriteAllBytes(Path.Combine(OutputDirectory, label + ".rgba32f"), texture.GetRawTextureData<byte>().ToArray());
                // PNG只供看图；浮点原始数据用于零密度与解析积分的精确比较。
                var preview = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
                preview.SetPixels(pixels);
                preview.Apply();
                File.WriteAllBytes(Path.Combine(OutputDirectory, label + ".png"), preview.EncodeToPNG());
                UnityEngine.Object.DestroyImmediate(preview);
                string json = JsonUtility.ToJson(result, true);
                File.WriteAllText(Path.Combine(OutputDirectory, label + ".json"), json);
                return json;
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        /// <summary>结束回读时解除临时目标，让GameView继续正常显示；不把测试RT保存到场景。</summary>
        public static void EndCapture()
        {
            var camera = Camera.main;
            RenderPipelineManager.endCameraRendering -= OnCameraRendered;
            var target = camera.targetTexture;
            camera.targetTexture = null;
            if (target != null) { target.Release(); UnityEngine.Object.DestroyImmediate(target); }
            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
        }
    }
}
