using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkSouls.Rendering.Editor
{
    /// <summary>R3第二步新增：回读自然完成的SceneView诊断帧，用原生BoxCollider独立检查盒内路径。</summary>
    public static class LocalFogPathValidation
    {
        /// <summary>等待自然相机帧时阻止重复登记回读。</summary>
        private static bool s_Busy;

        /// <summary>保存本次Unity图形设备、样本和误差；距离单位为米。</summary>
        [Serializable]
        private sealed class Result
        {
            /// <summary>检查名称。</summary>
            public string label;
            /// <summary>实际图形设备。</summary>
            public string device;
            /// <summary>实际回读相机类型。</summary>
            public string cameraType;
            /// <summary>是否正在播放。</summary>
            public bool playing;
            /// <summary>完成回读的自然帧数量。</summary>
            public int renderedFrames;
            /// <summary>参加CPU与GPU比较的像素数量。</summary>
            public int samples;
            /// <summary>CPU参考路径大于零的样本数量。</summary>
            public int intersections;
            /// <summary>路径长度最大绝对误差。</summary>
            public float maxError;
            /// <summary>路径长度平均绝对误差。</summary>
            public float meanError;
            /// <summary>保存超过阈值样本的诊断信息，便于区分求交错误与参考查询差异。</summary>
            public string details;
            /// <summary>GPU红通道最小值。</summary>
            public float minimum = float.MaxValue;
            /// <summary>GPU红通道最大值。</summary>
            public float maximum = float.MinValue;
        }

        /// <summary>登记一次自然SceneView帧回读；完成后恢复该SceneView原构图与显示开关。</summary>
        public static void Capture(string label, bool compareGeometry = true, Camera sourceCamera = null)
        {
            if (s_Busy) throw new InvalidOperationException("上一次诊断帧尚未回读。");
            var volume = LocalFogVolume.Active;
            // R3第三步新增：允许在独立合成预览中指定相机，旧诊断调用方式保持不变。
            var source = sourceCamera != null ? sourceCamera : GameObject.Find("Local Fog Volume Preview Camera").GetComponent<Camera>();
            var view = SceneView.lastActiveSceneView;
            if (volume == null || view == null) throw new InvalidOperationException("需要局部雾预览场景和SceneView。");
            var pivot = view.pivot;
            var rotation = view.rotation;
            var size = view.size;
            bool orthographic = view.orthographic;
            bool effects = view.sceneViewState.showImageEffects;
            bool gizmos = view.drawGizmos;
            bool grid = view.showGrid;
            view.orthographic = false;
            view.sceneViewState.showImageEffects = false;
            view.drawGizmos = false;
            view.showGrid = false;
            view.rotation = source.transform.rotation;
            view.size = 10;
            view.pivot = source.transform.position + source.transform.forward * view.cameraDistance;
            s_Busy = true;
            SessionState.SetString("LocalFogPath.Last", "PENDING");
            Action<ScriptableRenderContext, Camera> handler = null;
            handler = (context, camera) =>
            {
                if (camera != view.camera) return;
                RenderPipelineManager.endCameraRendering -= handler;
                try { SessionState.SetString("LocalFogPath.Last", ReadFrame(label, camera, volume, compareGeometry)); }
                catch (Exception exception) { SessionState.SetString("LocalFogPath.Last", exception.ToString()); }
                finally
                {
                    view.orthographic = orthographic;
                    view.rotation = rotation;
                    view.size = size;
                    view.pivot = pivot;
                    view.sceneViewState.showImageEffects = effects;
                    view.drawGizmos = gizmos;
                    view.showGrid = grid;
                    s_Busy = false;
                }
            };
            RenderPipelineManager.endCameraRendering += handler;
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }

        /// <summary>回读当前帧并与临时BoxCollider的正反射线查询比较；不复制Shader的分轴求交公式。</summary>
        private static string ReadFrame(string label, Camera camera, LocalFogVolume volume, bool compareGeometry)
        {
            var target = camera.targetTexture;
            var previous = RenderTexture.active;
            var texture = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
            var queryObject = new GameObject("Local Fog CPU Query");
            queryObject.hideFlags = HideFlags.HideAndDontSave;
            queryObject.layer = 2;
            queryObject.transform.SetPositionAndRotation(volume.transform.position, volume.transform.rotation);
            queryObject.transform.localScale = compareGeometry ? volume.transform.lossyScale : Vector3.one;
            var box = queryObject.AddComponent<BoxCollider>();
            try
            {
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                texture.Apply();
                var pixels = texture.GetPixels();
                var result = new Result { label = label, device = SystemInfo.graphicsDeviceType.ToString(), cameraType = camera.cameraType.ToString(), playing = Application.isPlaying, renderedFrames = 1 };
                foreach (var pixel in pixels)
                {
                    if (float.IsNaN(pixel.r) || float.IsInfinity(pixel.r)) throw new InvalidOperationException("GPU出现非有限输出。");
                    result.minimum = Mathf.Min(result.minimum, pixel.r);
                    result.maximum = Mathf.Max(result.maximum, pixel.r);
                }
                Physics.SyncTransforms();
                float reach = Vector3.Distance(camera.transform.position, volume.transform.position) + volume.transform.lossyScale.magnitude + 10;
                var details = new System.Text.StringBuilder();
                // 大坐标下ViewportPointToRay内部的近裁剪面世界点相减也可能丢失精度。
                // 原生相机先给出局部视锥角点，再只旋转方向，避免参考射线本身带入大平移误差。
                var corners = new Vector3[4];
                camera.CalculateFrustumCorners(new Rect(0, 0, 1, 1), 1, Camera.MonoOrStereoscopicEye.Mono, corners);
                for (int y = 17; compareGeometry && y < target.height; y += 41)
                for (int x = 19; x < target.width; x += 43)
                {
                    float u = (x + .5f) / target.width;
                    float v = (y + .5f) / target.height;
                    var bottom = Vector3.Lerp(corners[0], corners[3], u);
                    var top = Vector3.Lerp(corners[1], corners[2], u);
                    var direction = camera.transform.TransformDirection(Vector3.Lerp(bottom, top, v)).normalized;
                    var ray = new Ray(camera.transform.position, direction);
                    float expected = ReferenceLength(box, ray, reach);
                    float actual = pixels[y * target.width + x].r * volume.whiteDistance;
                    // 灰度超过标尺时饱和，参考值也按同一显示范围限制。
                    expected = Mathf.Min(expected, volume.whiteDistance);
                    float error = Mathf.Abs(expected - actual);
                    if (error > .05f && details.Length < 2500)
                    {
                        RaycastHit debugHit;
                        bool debugSurface = Physics.Raycast(ray, out debugHit, reach);
                        details.AppendLine("pixel="+x+","+y+" expected="+expected+" actual="+actual+" direction="+direction+" surface="+(debugSurface?debugHit.collider.name+"@"+debugHit.distance:"sky"));
                    }
                    result.maxError = Mathf.Max(result.maxError, error);
                    result.meanError += error;
                    result.samples++;
                    if (expected > .001f) result.intersections++;
                }
                result.meanError /= Mathf.Max(1, result.samples);
                result.details = details.ToString();
                string directory = Path.GetFullPath(label.StartsWith("render-") ? ".workbuddy/validation/localfog-render" : ".workbuddy/validation/localfog-ray");
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, label + ".rgba32f"), texture.GetRawTextureData<byte>().ToArray());
                var preview = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false, true);
                try
                {
                    preview.SetPixels(pixels);
                    preview.Apply();
                    File.WriteAllBytes(Path.Combine(directory, label + ".png"), preview.EncodeToPNG());
                }
                finally { UnityEngine.Object.DestroyImmediate(preview); }
                string json = JsonUtility.ToJson(result, true);
                File.WriteAllText(Path.Combine(directory, label + ".json"), json);
                return json;
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(queryObject);
            }
        }

        /// <summary>用Collider的正反方向命中获取进入与离开距离，再由场景物理表面截断。</summary>
        private static float ReferenceLength(BoxCollider box, Ray ray, float reach)
        {
            Vector3 local = box.transform.InverseTransformPoint(ray.origin);
            bool inside = Mathf.Abs(local.x) <= .5f && Mathf.Abs(local.y) <= .5f && Mathf.Abs(local.z) <= .5f;
            RaycastHit enterHit;
            if (!inside && !box.Raycast(ray, out enterHit, reach)) return 0;
            float enter = 0;
            if (!inside)
            {
                box.Raycast(ray, out enterHit, reach);
                enter = enterHit.distance;
            }
            RaycastHit exitHit;
            if (!box.Raycast(new Ray(ray.GetPoint(reach), -ray.direction), out exitHit, reach)) return 0;
            float exit = reach - exitHit.distance;
            RaycastHit surface;
            // 临时查询盒位于IgnoreRaycast层，不参与场景表面查询。
            if (Physics.Raycast(ray, out surface, reach)) exit = Mathf.Min(exit, surface.distance);
            return Mathf.Max(0, exit - enter);
        }
    }
}
