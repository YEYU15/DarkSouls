using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Unity.Profiling.LowLevel;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

/// <summary>自动加载 ProfilerCaptures 目录下的打包性能录像，导出覆盖主线程、渲染线程、全量计数器、真实 GC 归因及多尖峰帧调用树的详细 Markdown 分析报告。</summary>
public static class ProfilerBaselineExporter
{
    /// <summary>保存 Unity Profiler 二进制录像的项目相对目录。</summary>
    private const string CapturesDirectory = "ProfilerCaptures";

    /// <summary>导出性能基线分析报告的文档目录。</summary>
    private const string OutputDirectory = "docs/性能优化";

    /// <summary>主线程在 Profiler 中的线程索引。</summary>
    private const int MainThreadIndex = 0;

    /// <summary>单个性能标记在采样区间内的汇总统计数据。</summary>
    private sealed class MarkerAccumulator
    {
        /// <summary>累计包含子调用在内的总耗时，单位为毫秒。</summary>
        public double TotalMs;

        /// <summary>单帧最大总耗时，单位为毫秒。</summary>
        public double MaxTotalMs;

        /// <summary>累计自身耗时，单位为毫秒。</summary>
        public double TotalSelfMs;

        /// <summary>单帧最大自身耗时，单位为毫秒。</summary>
        public double MaxSelfMs;

        /// <summary>该标记出现的总调用次数（跨帧累计）。</summary>
        public long TotalCalls;

        /// <summary>该标记出现过的帧数。</summary>
        public int PresentFrames;
    }

    /// <summary>单个托管内存分配直接调用方的汇总统计数据。</summary>
    private sealed class GcSourceAccumulator
    {
        /// <summary>累计分配的托管内存字节数。</summary>
        public long TotalBytes;

        /// <summary>单帧内最大分配的托管内存字节数。</summary>
        public long MaxFrameBytes;

        /// <summary>发生最大单帧分配时对应的帧号。</summary>
        public int MaxBytesFrame = -1;

        /// <summary>累计调用分配的次数。</summary>
        public long TotalAllocCalls;

        /// <summary>产生非零分配的帧数。</summary>
        public int AllocFrames;
    }

    /// <summary>单个性能计数器在采样区间内的统计汇总。</summary>
    private sealed class CounterAccumulator
    {
        /// <summary>计数器名称。</summary>
        public string Name;

        /// <summary>计数器在当前录像中的 MarkerId。</summary>
        public int MarkerId;

        /// <summary>计数器原始分类编号。</summary>
        public ushort Category;

        /// <summary>累计样本值。</summary>
        public double Sum;

        /// <summary>样本最大值。</summary>
        public double Max = double.MinValue;

        /// <summary>样本最小值。</summary>
        public double Min = double.MaxValue;

        /// <summary>发生最大值时的帧号。</summary>
        public int MaxFrame = -1;

        /// <summary>有效样本数。</summary>
        public int Count;
    }

    /// <summary>单帧内暂存的节点统计，用于在帧末按帧精确更新出现帧数与单帧峰值。</summary>
    private struct FrameMarkerSample
    {
        /// <summary>本帧该标记累计总耗时。</summary>
        public double TotalMs;

        /// <summary>本帧该标记累计自身耗时。</summary>
        public double SelfMs;

        /// <summary>本帧该标记调用次数。</summary>
        public int Calls;
    }

    /// <summary>单帧内暂存的 GC 来源分配量。</summary>
    private struct FrameGcSample
    {
        /// <summary>本帧该来源产生的托管内存分配字节数。</summary>
        public long Bytes;

        /// <summary>本帧该来源触发的分配次数。</summary>
        public int Calls;
    }

    /// <summary>单帧关键时间摘要，用于筛选 Top N 卡顿帧与分位数统计。</summary>
    private struct FrameRecord
    {
        /// <summary>帧号。</summary>
        public int FrameIndex;

        /// <summary>CPU 帧耗时（毫秒）。</summary>
        public double CpuMs;

        /// <summary>GPU 帧耗时（毫秒）。</summary>
        public double GpuMs;

        /// <summary>本帧总 GC 分配字节数。</summary>
        public long GcBytes;
    }

    /// <summary>读取 ProfilerCaptures 中所有 Before_*.data 录像并导出优化前基线分析报告。</summary>
    [MenuItem("Tools/性能优化/导出优化前基线分析报告")]
    public static void ExportBeforeBaselineReport()
    {
        ExportByPrefix("Before_", "优化前打包基线分析报告.md", "优化前打包基线分析报告");
    }

    /// <summary>读取 ProfilerCaptures 中所有 After_*.data 录像并导出优化后基线分析报告。</summary>
    [MenuItem("Tools/性能优化/导出优化后基线分析报告")]
    public static void ExportAfterBaselineReport()
    {
        ExportByPrefix("After_", "优化后打包基线分析报告.md", "优化后打包基线分析报告");
    }

    /// <summary>按文件名前缀扫描录像文件，逐份解析并写入统一的 Markdown 报告文件。</summary>
    private static void ExportByPrefix(string filePrefix, string outputFileName, string reportTitle)
    {
        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string capturesPath = Path.Combine(projectRoot, CapturesDirectory);
        if (!Directory.Exists(capturesPath))
        {
            Debug.LogError("未找到录像目录：" + capturesPath);
            return;
        }

        string[] captureFiles = Directory.GetFiles(capturesPath, filePrefix + "*.data", SearchOption.AllDirectories)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (captureFiles.Length == 0)
        {
            Debug.LogWarning("未在 " + CapturesDirectory + " 中找到以 " + filePrefix + " 开头的 .data 文件。");
            return;
        }

        var report = new StringBuilder(65536);
        report.AppendLine("# " + reportTitle);
        report.AppendLine();
        report.AppendLine("- **导出时间**：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        report.AppendLine("- **分析录像数**：" + captureFiles.Length);
        report.AppendLine("- **区间裁剪规则**：每份录像自动剔除开头与结尾各 5%（最少 10 帧，仅当总帧数大于 40 帧时裁剪），避开 `Alt + Tab` 切窗口干扰。");
        report.AppendLine();

        try
        {
            for (int i = 0; i < captureFiles.Length; i++)
            {
                string filePath = captureFiles[i];
                string fileName = Path.GetFileName(filePath);
                EditorUtility.DisplayProgressBar("导出完整性能基线报告", "正在分析：" + fileName, (float)i / captureFiles.Length);
                AnalyzeSingleCapture(filePath, report);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        string outputFolder = Path.Combine(projectRoot, OutputDirectory);
        Directory.CreateDirectory(outputFolder);
        string outputPath = Path.Combine(outputFolder, outputFileName);
        File.WriteAllText(outputPath, report.ToString(), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        Debug.Log("完整性能基线报告导出完成：" + outputPath);
    }

    /// <summary>加载单份 .data 录像文件，统计主线程、渲染线程、全量计数器、真实 GC 归因及多尖峰帧调用树。</summary>
    private static void AnalyzeSingleCapture(string filePath, StringBuilder report)
    {
        string fileName = Path.GetFileName(filePath);
        ProfilerDriver.ClearAllFrames();
        if (!ProfilerDriver.LoadProfile(filePath, false))
        {
            report.AppendLine("## " + fileName);
            report.AppendLine();
            report.AppendLine("加载失败：Unity Profiler 无法读取该文件。");
            report.AppendLine();
            return;
        }

        int firstFrame = ProfilerDriver.firstFrameIndex;
        int lastFrame = ProfilerDriver.lastFrameIndex;
        int totalFrames = lastFrame >= firstFrame ? (lastFrame - firstFrame + 1) : 0;

        report.AppendLine("## " + fileName);
        report.AppendLine();

        if (totalFrames <= 0)
        {
            report.AppendLine("该录像不包含有效帧数据。");
            report.AppendLine();
            return;
        }

        int trim = totalFrames > 40 ? Math.Max(10, totalFrames / 20) : 0;
        int startFrame = firstFrame + trim;
        int endFrame = lastFrame - trim;

        int renderThreadIndex = FindThreadIndexByName(startFrame, "Render Thread");

        var frameRecords = new List<FrameRecord>(endFrame - startFrame + 1);
        var counters = new Dictionary<string, CounterAccumulator>(128);
        var mainMarkers = new Dictionary<string, MarkerAccumulator>(1024);
        var renderMarkers = new Dictionary<string, MarkerAccumulator>(256);
        var gcSources = new Dictionary<string, GcSourceAccumulator>(256);

        var frameMarkers = new Dictionary<string, FrameMarkerSample>(256);
        var frameGc = new Dictionary<string, FrameGcSample>(64);
        var childrenBuffer = new List<int>(256);
        bool countersDiscovered = false;

        int gcCollectCount = 0;
        double gcCollectTotalMs = 0.0;
        double gcCollectMaxMs = 0.0;
        int gcCollectMaxFrame = -1;

        for (int frame = startFrame; frame <= endFrame; frame++)
        {
            using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(
                frame,
                MainThreadIndex,
                HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                HierarchyFrameDataView.columnTotalTime,
                false))
            {
                if (view == null || !view.valid) continue;

                if (!countersDiscovered)
                {
                    DiscoverCounters(view, counters);
                    countersDiscovered = true;
                }

                SampleDiscoveredCounters(view, frame, counters);

                long gcThisFrame = 0;
                if (counters.TryGetValue("GC Allocated In Frame", out CounterAccumulator gcCounter) && view.HasCounterValue(gcCounter.MarkerId))
                {
                    gcThisFrame = view.GetCounterValueAsLong(gcCounter.MarkerId);
                }

                frameRecords.Add(new FrameRecord
                {
                    FrameIndex = frame,
                    CpuMs = view.frameTimeMs,
                    GpuMs = view.frameGpuTimeMs > 0f ? view.frameGpuTimeMs : 0.0,
                    GcBytes = gcThisFrame
                });

                frameMarkers.Clear();
                frameGc.Clear();

                CollectHierarchyMarkers(
                    view,
                    view.GetRootItemID(),
                    frame,
                    frameMarkers,
                    frameGc,
                    childrenBuffer,
                    ref gcCollectCount,
                    ref gcCollectTotalMs,
                    ref gcCollectMaxMs,
                    ref gcCollectMaxFrame);

                MergeFrameMarkers(frameMarkers, mainMarkers);
                MergeFrameGcSources(frame, frameGc, gcSources);
            }

            if (renderThreadIndex > 0)
            {
                using (HierarchyFrameDataView rtView = ProfilerDriver.GetHierarchyFrameDataView(
                    frame,
                    renderThreadIndex,
                    HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                    HierarchyFrameDataView.columnTotalTime,
                    false))
                {
                    if (rtView != null && rtView.valid)
                    {
                        frameMarkers.Clear();
                        CollectSimpleMarkers(rtView, rtView.GetRootItemID(), frameMarkers, childrenBuffer);
                        MergeFrameMarkers(frameMarkers, renderMarkers);
                    }
                }
            }
        }

        int analyzedFrames = frameRecords.Count;
        report.AppendLine($"- **原始帧范围**：`{firstFrame} ~ {lastFrame}`（共 `{totalFrames}` 帧）");
        report.AppendLine($"- **有效分析区间**：`{startFrame} ~ {endFrame}`（共 `{analyzedFrames}` 帧，已剔除头尾各 `{trim}` 帧）");
        report.AppendLine($"- **Render Thread 线程索引**：`{(renderThreadIndex > 0 ? renderThreadIndex.ToString() : "未采集")}`");
        report.AppendLine();

        if (analyzedFrames == 0)
        {
            report.AppendLine("未能从主线程读取到有效帧视图。");
            report.AppendLine();
            return;
        }

        AppendFrameSummarySection(report, frameRecords, gcCollectCount, gcCollectTotalMs, gcCollectMaxMs, gcCollectMaxFrame);
        AppendAllCountersSection(report, counters);
        AppendMajorPipelineStagesSection(report, analyzedFrames, mainMarkers);
        AppendTopProjectScriptsSection(report, analyzedFrames, mainMarkers);
        AppendTopSelfMarkersSection(report, "5. 主线程全局自身耗时 Top 15（按平均 Self Time 排序）", analyzedFrames, mainMarkers);
        if (renderMarkers.Count > 0)
        {
            AppendTopSelfMarkersSection(report, "6. 渲染线程（Render Thread）自身耗时 Top 15", analyzedFrames, renderMarkers);
        }
        AppendGcSourcesSection(report, analyzedFrames, gcSources);

        // 输出间隔至少 5 帧的 Top 3 最卡 CPU 帧，避免漏掉第二、第三大卡顿事件（如自动存档、特效初始化等）。
        var topSpikeFrames = SelectDistinctTopFrames(frameRecords, r => r.CpuMs, 3, 5);
        for (int i = 0; i < topSpikeFrames.Count; i++)
        {
            FrameRecord rec = topSpikeFrames[i];
            AppendSingleFrameBreakdown(
                report,
                $"8.{i + 1} CPU 尖峰帧 #{i + 1} 调用树拆解",
                rec.FrameIndex,
                rec.CpuMs,
                rec.GpuMs,
                0.25,
                5);
        }

        // 输出单帧 GC 峰值 Top 2（至少 2 KB 以上）。
        var topGcFrames = SelectDistinctTopFrames(frameRecords.Where(r => r.GcBytes >= 2048).ToList(), r => r.GcBytes, 2, 5);
        for (int i = 0; i < topGcFrames.Count; i++)
        {
            FrameRecord rec = topGcFrames[i];
            AppendSingleFrameGcBreakdown(
                report,
                $"9.{i + 1} 单帧 GC 峰值 #{i + 1} 调用树拆解",
                rec.FrameIndex,
                rec.GcBytes,
                256,
                6);
        }
    }

    /// <summary>在指定帧中按线程名称查找对应线程索引，未找到时返回 -1。</summary>
    private static int FindThreadIndexByName(int frameIndex, string targetThreadName)
    {
        for (int threadIndex = 0; threadIndex < 64; threadIndex++)
        {
            using (RawFrameDataView raw = ProfilerDriver.GetRawFrameDataView(frameIndex, threadIndex))
            {
                if (raw == null || !raw.valid) break;
                if (string.Equals(raw.threadName, targetThreadName, StringComparison.OrdinalIgnoreCase))
                {
                    return threadIndex;
                }
            }
        }
        return -1;
    }

    /// <summary>从当前帧自动发现录像内真实存在的全部 Counter 标记，避免硬编码名称遗漏 Draw Calls / Batches / Physics 等指标。</summary>
    private static void DiscoverCounters(HierarchyFrameDataView view, Dictionary<string, CounterAccumulator> counters)
    {
        var allMarkers = new List<FrameDataView.MarkerInfo>(1024);
        view.GetMarkers(allMarkers);
        for (int i = 0; i < allMarkers.Count; i++)
        {
            FrameDataView.MarkerInfo info = allMarkers[i];
            if ((info.flags & MarkerFlags.Counter) == 0) continue;
            if (string.IsNullOrEmpty(info.name) || counters.ContainsKey(info.name)) continue;

            counters[info.name] = new CounterAccumulator
            {
                Name = info.name,
                MarkerId = info.id,
                Category = info.category
            };
        }
    }

    /// <summary>采样当前帧中全部已发现计数器的数值并累计均值与峰值。</summary>
    private static void SampleDiscoveredCounters(HierarchyFrameDataView view, int frameIndex, Dictionary<string, CounterAccumulator> counters)
    {
        foreach (var kv in counters)
        {
            CounterAccumulator acc = kv.Value;
            if (!view.HasCounterValue(acc.MarkerId)) continue;

            double val = view.GetCounterValueAsDouble(acc.MarkerId);
            if (double.IsNaN(val) || double.IsInfinity(val)) continue;

            acc.Count++;
            acc.Sum += val;
            if (val > acc.Max)
            {
                acc.Max = val;
                acc.MaxFrame = frameIndex;
            }
            if (val < acc.Min)
            {
                acc.Min = val;
            }
        }
    }

    /// <summary>输出帧耗时、分位数、GPU 耗时与 GC 回收汇总表格。</summary>
    private static void AppendFrameSummarySection(
        StringBuilder report,
        List<FrameRecord> records,
        int gcCollectCount,
        double gcCollectTotalMs,
        double gcCollectMaxMs,
        int gcCollectMaxFrame)
    {
        var cpuTimes = records.Select(r => r.CpuMs).ToList();
        var gpuRecords = records.Where(r => r.GpuMs > 0.0).ToList();
        int analyzedFrames = records.Count;

        double cpuMean = cpuTimes.Average();
        double cpuMedian = Percentile(cpuTimes, 0.50);
        double cpuP95 = Percentile(cpuTimes, 0.95);
        double cpuP99 = Percentile(cpuTimes, 0.99);
        FrameRecord maxCpuRec = records.OrderByDescending(r => r.CpuMs).First();
        int over16Count = cpuTimes.Count(ms => ms > 16.67);

        report.AppendLine("### 1. 帧耗时与帧率概况");
        report.AppendLine();
        report.AppendLine("| 指标 | 数值 |");
        report.AppendLine("| :--- | :--- |");
        report.AppendLine($"| 平均 CPU 帧耗时 / 估算平均帧率 | `{cpuMean:F2} ms` / `{1000.0 / Math.Max(0.01, cpuMean):F1} FPS` |");
        report.AppendLine($"| CPU 中位帧耗时（Median） | `{cpuMedian:F2} ms`（`{1000.0 / Math.Max(0.01, cpuMedian):F1} FPS`） |");
        report.AppendLine($"| CPU P95 / P99 帧耗时 | `{cpuP95:F2} ms` / `{cpuP99:F2} ms`（1% Low ≈ `{1000.0 / Math.Max(0.01, cpuP99):F1} FPS`） |");
        report.AppendLine($"| CPU 最卡单帧 | `{maxCpuRec.CpuMs:F2} ms`（第 `{maxCpuRec.FrameIndex}` 帧） |");
        report.AppendLine($"| CPU 超出 60 FPS（>16.67 ms）帧占比 | `{over16Count}/{analyzedFrames}`（`{100.0 * over16Count / analyzedFrames:F1}%`） |");

        if (gpuRecords.Count > 0)
        {
            var gpuTimes = gpuRecords.Select(r => r.GpuMs).ToList();
            double gpuMean = gpuTimes.Average();
            double gpuMedian = Percentile(gpuTimes, 0.50);
            double gpuP95 = Percentile(gpuTimes, 0.95);
            FrameRecord maxGpuRec = gpuRecords.OrderByDescending(r => r.GpuMs).First();
            int gpuOver16 = gpuTimes.Count(ms => ms > 16.67);
            report.AppendLine($"| GPU 平均 / 中位 / P95 / 最大耗时 | `{gpuMean:F2} ms` / `{gpuMedian:F2} ms` / `{gpuP95:F2} ms` / `{maxGpuRec.GpuMs:F2} ms`（最重第 `{maxGpuRec.FrameIndex}` 帧） |");
            report.AppendLine($"| GPU 超出 60 FPS（>16.67 ms）帧占比 | `{gpuOver16}/{gpuRecords.Count}`（`{100.0 * gpuOver16 / gpuRecords.Count:F1}%`） |");
        }
        else
        {
            report.AppendLine("| GPU 帧耗时 | 未采集到 GPU 时间 |");
        }

        report.AppendLine($"| GC.Collect 触发次数 / 最大单次停顿 | `{gcCollectCount}` 次 / `{gcCollectMaxMs:F2} ms`（总计 `{gcCollectTotalMs:F2} ms`，最重第 `{gcCollectMaxFrame}` 帧） |");
        report.AppendLine();
    }

    /// <summary>按渲染、内存、物理及其他四大类输出录像中实际采集到的全部非零性能计数器。</summary>
    private static void AppendAllCountersSection(StringBuilder report, Dictionary<string, CounterAccumulator> counters)
    {
        report.AppendLine("### 2. 全量渲染、内存与物理计数器（自动枚举录像真实 Counter）");
        report.AppendLine();

        var validCounters = counters.Values
            .Where(c => c.Count > 0 && Math.Abs(c.Max) > 0.0001)
            .OrderBy(c => CounterSortGroup(c.Name))
            .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        report.AppendLine("| 分类 | 计数器名称 | 平均值 | 峰值（帧号） |");
        report.AppendLine("| :--- | :--- | :--- | :--- |");

        for (int i = 0; i < validCounters.Count; i++)
        {
            CounterAccumulator c = validCounters[i];
            double avg = c.Sum / c.Count;
            string groupLabel = CounterGroupLabel(c.Name);
            string avgText = FormatCounterValue(c.Name, avg);
            string maxText = FormatCounterValue(c.Name, c.Max);
            report.AppendLine($"| {groupLabel} | `{c.Name}` | `{avgText}` | `{maxText}`（第 `{c.MaxFrame}` 帧） |");
        }
        report.AppendLine();
    }

    /// <summary>按主循环核心子系统阶段输出平均 Total Time，帮助快速定位是脚本、物理、动画还是渲染占主导。</summary>
    private static void AppendMajorPipelineStagesSection(StringBuilder report, int analyzedFrames, Dictionary<string, MarkerAccumulator> markers)
    {
        string[] stageNames =
        {
            "Update.ScriptRunBehaviourUpdate",
            "Update.ScriptRunDelayedDynamicFrameRate",
            "FixedUpdate.PhysicsFixedUpdate",
            "FixedUpdate.ScriptRunBehaviourFixedUpdate",
            "PreLateUpdate.ScriptRunBehaviourLateUpdate",
            "PostLateUpdate.PlayerUpdateCanvases",
            "PostLateUpdate.FinishFrameRendering",
            "Gfx.WaitForPresentOnGfxThread",
            "WaitForTargetFPS"
        };

        report.AppendLine("### 3. 主循环核心阶段耗时分布（按 Total Time）");
        report.AppendLine();
        report.AppendLine("| 阶段 Marker | 平均 Total ms | 最大 Total ms | 出现帧数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- |");

        for (int i = 0; i < stageNames.Length; i++)
        {
            string stage = stageNames[i];
            if (!markers.TryGetValue(stage, out MarkerAccumulator acc)) continue;
            report.AppendLine($"| `{stage}` | `{acc.TotalMs / analyzedFrames:F3} ms` | `{acc.MaxTotalMs:F2} ms` | `{acc.PresentFrames}` |");
        }
        report.AppendLine();
    }

    /// <summary>筛选项目脚本（Assembly-CSharp）的耗时排名，避免被底层引擎等待函数淹没。</summary>
    private static void AppendTopProjectScriptsSection(StringBuilder report, int analyzedFrames, Dictionary<string, MarkerAccumulator> markers)
    {
        report.AppendLine("### 4. 项目 C# 脚本耗时 Top 15（`Assembly-CSharp`，按平均 Total Time 排序）");
        report.AppendLine();
        report.AppendLine("| 排名 | 脚本方法 | 平均 Total ms | 最大 Total ms | 平均 Self ms | 出现帧数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");

        var topScripts = markers
            .Where(kv => kv.Key.StartsWith("Assembly-CSharp.dll!", StringComparison.Ordinal))
            .OrderByDescending(kv => kv.Value.TotalMs / analyzedFrames)
            .Take(15)
            .ToList();

        if (topScripts.Count == 0)
        {
            report.AppendLine("| - | 未采集到 Assembly-CSharp 标记 | - | - | - | - |");
        }
        else
        {
            for (int i = 0; i < topScripts.Count; i++)
            {
                var entry = topScripts[i];
                string shortName = entry.Key.Replace("Assembly-CSharp.dll!::", string.Empty);
                report.AppendLine($"| {i + 1} | `{shortName}` | `{entry.Value.TotalMs / analyzedFrames:F3} ms` | `{entry.Value.MaxTotalMs:F2} ms` | `{entry.Value.TotalSelfMs / analyzedFrames:F3} ms` | `{entry.Value.PresentFrames}` |");
            }
        }
        report.AppendLine();
    }

    /// <summary>输出指定线程全部标记按平均 Self Time 排名的前 15 项。</summary>
    private static void AppendTopSelfMarkersSection(StringBuilder report, string heading, int analyzedFrames, Dictionary<string, MarkerAccumulator> markers)
    {
        report.AppendLine("### " + heading);
        report.AppendLine();
        report.AppendLine("| 排名 | Marker 名称 | 平均 Self ms | 最大 Self ms | 出现帧数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- |");

        var topSelf = markers
            .OrderByDescending(kv => kv.Value.TotalSelfMs / analyzedFrames)
            .Take(15)
            .ToList();

        for (int i = 0; i < topSelf.Count; i++)
        {
            var entry = topSelf[i];
            report.AppendLine($"| {i + 1} | `{entry.Key}` | `{entry.Value.TotalSelfMs / analyzedFrames:F3} ms` | `{entry.Value.MaxSelfMs:F2} ms` | `{entry.Value.PresentFrames}` |");
        }
        report.AppendLine();
    }

    /// <summary>输出真实调用 GC.Alloc 的父级方法排行榜，直接对应 Profiler 的 Top contributors to GC allocations。</summary>
    private static void AppendGcSourcesSection(StringBuilder report, int analyzedFrames, Dictionary<string, GcSourceAccumulator> gcSources)
    {
        report.AppendLine("### 7. 托管内存分配来源 Top 20（按直接调用 `GC.Alloc` 的方法排名）");
        report.AppendLine();
        report.AppendLine("| 排名 | 触发 GC 的方法 / 调用链 | 区间总分配 | 平均每帧分配 | 单帧最大分配（帧号） | 分配帧数 |");
        report.AppendLine("| :--- | :--- | :--- | :--- | :--- | :--- |");

        var topGc = gcSources
            .Where(kv => kv.Value.TotalBytes > 0)
            .OrderByDescending(kv => kv.Value.TotalBytes)
            .Take(20)
            .ToList();

        if (topGc.Count == 0)
        {
            report.AppendLine("| - | 无非零托管内存分配 | 0 B | 0 B | 0 B | 0 |");
        }
        else
        {
            for (int i = 0; i < topGc.Count; i++)
            {
                var entry = topGc[i];
                long avgBytes = entry.Value.TotalBytes / analyzedFrames;
                string shortName = entry.Key.Replace("Assembly-CSharp.dll!::", string.Empty);
                report.AppendLine($"| {i + 1} | `{shortName}` | `{FormatBytes(entry.Value.TotalBytes)}` | `{FormatBytes(avgBytes)}` | `{FormatBytes(entry.Value.MaxFrameBytes)}`（第 `{entry.Value.MaxBytesFrame}` 帧） | `{entry.Value.AllocFrames}` |");
            }
        }
        report.AppendLine();
    }

    /// <summary>将指定帧的主线程 Hierarchy 调用树按耗时阈值展开为缩进文本，用于精准排查单帧尖峰。</summary>
    private static void AppendSingleFrameBreakdown(StringBuilder report, string title, int frameIndex, double cpuMs, double gpuMs, double minTotalMs, int maxDepth)
    {
        string gpuSuffix = gpuMs > 0.0 ? $"，GPU `{gpuMs:F2} ms`" : string.Empty;
        report.AppendLine($"### {title}（第 `{frameIndex}` 帧，CPU `{cpuMs:F2} ms`{gpuSuffix}）");
        report.AppendLine();
        report.AppendLine("```text");

        using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(
            frameIndex,
            MainThreadIndex,
            HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
            HierarchyFrameDataView.columnTotalTime,
            false))
        {
            if (view != null && view.valid)
            {
                int printedLines = 0;
                WriteTimeSubtree(view, view.GetRootItemID(), 0, maxDepth, minTotalMs, report, ref printedLines, 70);
            }
            else
            {
                report.AppendLine("无法读取该帧的 Hierarchy 视图。");
            }
        }

        report.AppendLine("```");
        report.AppendLine();
    }

    /// <summary>将指定帧中产生托管内存分配的调用路径展开为缩进树，用于定位突发性大额 GC 来源。</summary>
    private static void AppendSingleFrameGcBreakdown(StringBuilder report, string title, int frameIndex, long totalGcBytes, long minGcBytes, int maxDepth)
    {
        report.AppendLine($"### {title}（第 `{frameIndex}` 帧，本帧 GC 总计 `{FormatBytes(totalGcBytes)}`）");
        report.AppendLine();
        report.AppendLine("```text");

        using (HierarchyFrameDataView view = ProfilerDriver.GetHierarchyFrameDataView(
            frameIndex,
            MainThreadIndex,
            HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
            HierarchyFrameDataView.columnGcMemory,
            false))
        {
            if (view != null && view.valid)
            {
                int printedLines = 0;
                WriteGcSubtree(view, view.GetRootItemID(), 0, maxDepth, minGcBytes, report, ref printedLines, 70);
            }
            else
            {
                report.AppendLine("无法读取该帧的 GC 视图。");
            }
        }

        report.AppendLine("```");
        report.AppendLine();
    }

    /// <summary>从记录中按指定指标降序挑选彼此间隔至少 minFrameGap 帧的 Top N 尖峰帧。</summary>
    private static List<FrameRecord> SelectDistinctTopFrames(List<FrameRecord> records, Func<FrameRecord, double> selector, int maxCount, int minFrameGap)
    {
        var result = new List<FrameRecord>(maxCount);
        foreach (FrameRecord rec in records.OrderByDescending(selector))
        {
            if (result.Any(existing => Math.Abs(existing.FrameIndex - rec.FrameIndex) < minFrameGap)) continue;
            result.Add(rec);
            if (result.Count >= maxCount) break;
        }
        return result;
    }

    /// <summary>递归输出单帧耗时超过阈值的调用树节点。</summary>
    private static void WriteTimeSubtree(
        HierarchyFrameDataView view,
        int itemId,
        int depth,
        int maxDepth,
        double minTotalMs,
        StringBuilder report,
        ref int printedLines,
        int maxLines)
    {
        if (depth > maxDepth || printedLines >= maxLines) return;

        var children = new List<int>(32);
        view.GetItemChildren(itemId, children);
        for (int i = 0; i < children.Count; i++)
        {
            if (printedLines >= maxLines) return;
            int childId = children[i];
            double totalMs = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnTotalTime);
            if (totalMs < minTotalMs) continue;

            double selfMs = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnSelfTime);
            int calls = (int)Math.Round(view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnCalls));
            long gcBytes = ParseGcColumnBytes(view, childId);
            string name = view.GetItemName(childId).Replace("Assembly-CSharp.dll!::", string.Empty);

            string indent = new string(' ', depth * 2);
            string gcSuffix = gcBytes > 0 ? $" | GC: {FormatBytes(gcBytes)}" : string.Empty;
            report.AppendLine($"{indent}- {name} | Total: {totalMs:F2} ms | Self: {selfMs:F2} ms | Calls: {calls}{gcSuffix}");
            printedLines++;

            WriteTimeSubtree(view, childId, depth + 1, maxDepth, minTotalMs, report, ref printedLines, maxLines);
        }
    }

    /// <summary>递归输出单帧 GC 分配超过阈值的调用树节点。</summary>
    private static void WriteGcSubtree(
        HierarchyFrameDataView view,
        int itemId,
        int depth,
        int maxDepth,
        long minGcBytes,
        StringBuilder report,
        ref int printedLines,
        int maxLines)
    {
        if (depth > maxDepth || printedLines >= maxLines) return;

        var children = new List<int>(32);
        view.GetItemChildren(itemId, children);
        for (int i = 0; i < children.Count; i++)
        {
            if (printedLines >= maxLines) return;
            int childId = children[i];
            long gcBytes = ParseGcColumnBytes(view, childId);
            if (gcBytes < minGcBytes) continue;

            double totalMs = view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnTotalTime);
            int calls = (int)Math.Round(view.GetItemColumnDataAsDouble(childId, HierarchyFrameDataView.columnCalls));
            string name = view.GetItemName(childId).Replace("Assembly-CSharp.dll!::", string.Empty);

            string indent = new string(' ', depth * 2);
            report.AppendLine($"{indent}- {name} | GC: {FormatBytes(gcBytes)} | Calls: {calls} | Total: {totalMs:F2} ms");
            printedLines++;

            WriteGcSubtree(view, childId, depth + 1, maxDepth, minGcBytes, report, ref printedLines, maxLines);
        }
    }

    /// <summary>遍历单帧主线程调用树，汇总标记耗时并将 GC.Alloc 准确归因到其直接调用方法。</summary>
    private static void CollectHierarchyMarkers(
        HierarchyFrameDataView view,
        int rootId,
        int frameIndex,
        Dictionary<string, FrameMarkerSample> frameMarkers,
        Dictionary<string, FrameGcSample> frameGc,
        List<int> childrenBuffer,
        ref int gcCollectCount,
        ref double gcCollectTotalMs,
        ref double gcCollectMaxMs,
        ref int gcCollectMaxFrame)
    {
        var stack = new Stack<(int itemId, string ownerName, string parentOwnerName)>(128);
        stack.Push((rootId, string.Empty, string.Empty));

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            int itemId = current.itemId;
            string currentName = itemId == rootId ? string.Empty : view.GetItemName(itemId);
            bool isGcLeaf = currentName == "GC.Alloc";

            string nextOwner = isGcLeaf ? current.ownerName : currentName;
            string nextParentOwner = isGcLeaf ? current.parentOwnerName : current.ownerName;

            childrenBuffer.Clear();
            view.GetItemChildren(itemId, childrenBuffer);

            long childGcSum = 0;
            for (int i = 0; i < childrenBuffer.Count; i++)
            {
                int childId = childrenBuffer[i];
                childGcSum += ParseGcColumnBytes(view, childId);
                stack.Push((childId, nextOwner, nextParentOwner));
            }

            if (itemId == rootId || string.IsNullOrEmpty(currentName)) continue;

            double totalMs = view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnTotalTime);
            double selfMs = view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnSelfTime);
            int calls = (int)Math.Round(view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnCalls));
            long totalGcBytes = ParseGcColumnBytes(view, itemId);
            long selfGcBytes = Math.Max(0L, totalGcBytes - childGcSum);

            if (currentName == "GC.Collect" && totalMs > 0.0)
            {
                gcCollectCount++;
                gcCollectTotalMs += totalMs;
                if (totalMs > gcCollectMaxMs)
                {
                    gcCollectMaxMs = totalMs;
                    gcCollectMaxFrame = frameIndex;
                }
            }

            AddFrameMarkerSample(frameMarkers, currentName, totalMs, selfMs, calls);

            long attributedGc = isGcLeaf ? totalGcBytes : selfGcBytes;
            if (attributedGc > 0)
            {
                string sourceKey = isGcLeaf
                    ? BuildGcSourceKey(current.parentOwnerName, current.ownerName)
                    : BuildGcSourceKey(current.ownerName, currentName);

                if (frameGc.TryGetValue(sourceKey, out FrameGcSample gcExisting))
                {
                    gcExisting.Bytes += attributedGc;
                    gcExisting.Calls += Math.Max(1, calls);
                    frameGc[sourceKey] = gcExisting;
                }
                else
                {
                    frameGc[sourceKey] = new FrameGcSample
                    {
                        Bytes = attributedGc,
                        Calls = Math.Max(1, calls)
                    };
                }
            }
        }
    }

    /// <summary>轻量遍历非主线程（如 Render Thread）调用树，只汇总节点总耗时与自身耗时。</summary>
    private static void CollectSimpleMarkers(
        HierarchyFrameDataView view,
        int rootId,
        Dictionary<string, FrameMarkerSample> frameMarkers,
        List<int> childrenBuffer)
    {
        var stack = new Stack<int>(64);
        stack.Push(rootId);

        while (stack.Count > 0)
        {
            int itemId = stack.Pop();
            childrenBuffer.Clear();
            view.GetItemChildren(itemId, childrenBuffer);
            for (int i = 0; i < childrenBuffer.Count; i++)
            {
                stack.Push(childrenBuffer[i]);
            }

            if (itemId == rootId) continue;
            string name = view.GetItemName(itemId);
            if (string.IsNullOrEmpty(name)) continue;

            double totalMs = view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnTotalTime);
            double selfMs = view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnSelfTime);
            int calls = (int)Math.Round(view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnCalls));
            AddFrameMarkerSample(frameMarkers, name, totalMs, selfMs, calls);
        }
    }

    /// <summary>累加单帧内同名标记的耗时与调用次数。</summary>
    private static void AddFrameMarkerSample(Dictionary<string, FrameMarkerSample> frameMarkers, string name, double totalMs, double selfMs, int calls)
    {
        if (frameMarkers.TryGetValue(name, out FrameMarkerSample existing))
        {
            existing.TotalMs += totalMs;
            existing.SelfMs += selfMs;
            existing.Calls += calls;
            frameMarkers[name] = existing;
        }
        else
        {
            frameMarkers[name] = new FrameMarkerSample
            {
                TotalMs = totalMs,
                SelfMs = selfMs,
                Calls = calls
            };
        }
    }

    /// <summary>生成易读的 GC 来源标识（保留直接方法名及上一层上下文）。</summary>
    private static string BuildGcSourceKey(string parentName, string methodName)
    {
        if (string.IsNullOrEmpty(methodName)) return "GC.Alloc（未关联调用方）";
        if (string.IsNullOrEmpty(parentName) || parentName == "PlayerLoop") return methodName;
        return parentName + " -> " + methodName;
    }

    /// <summary>将单帧统计合并到跨帧标记汇总字典中。</summary>
    private static void MergeFrameMarkers(Dictionary<string, FrameMarkerSample> frameMarkers, Dictionary<string, MarkerAccumulator> totalMarkers)
    {
        foreach (var kv in frameMarkers)
        {
            if (!totalMarkers.TryGetValue(kv.Key, out MarkerAccumulator acc))
            {
                acc = new MarkerAccumulator();
                totalMarkers[kv.Key] = acc;
            }

            acc.PresentFrames++;
            acc.TotalMs += kv.Value.TotalMs;
            acc.TotalSelfMs += kv.Value.SelfMs;
            acc.TotalCalls += kv.Value.Calls;
            if (kv.Value.TotalMs > acc.MaxTotalMs) acc.MaxTotalMs = kv.Value.TotalMs;
            if (kv.Value.SelfMs > acc.MaxSelfMs) acc.MaxSelfMs = kv.Value.SelfMs;
        }
    }

    /// <summary>将单帧 GC 来源分配量合并到跨帧汇总字典中。</summary>
    private static void MergeFrameGcSources(int frameIndex, Dictionary<string, FrameGcSample> frameGc, Dictionary<string, GcSourceAccumulator> totalGc)
    {
        foreach (var kv in frameGc)
        {
            if (!totalGc.TryGetValue(kv.Key, out GcSourceAccumulator acc))
            {
                acc = new GcSourceAccumulator();
                totalGc[kv.Key] = acc;
            }

            acc.AllocFrames++;
            acc.TotalBytes += kv.Value.Bytes;
            acc.TotalAllocCalls += kv.Value.Calls;
            if (kv.Value.Bytes > acc.MaxFrameBytes)
            {
                acc.MaxFrameBytes = kv.Value.Bytes;
                acc.MaxBytesFrame = frameIndex;
            }
        }
    }

    /// <summary>读取 HierarchyFrameDataView 节点对应的托管内存分配字节数。</summary>
    private static long ParseGcColumnBytes(HierarchyFrameDataView view, int itemId)
    {
        return (long)Math.Round(view.GetItemColumnDataAsDouble(itemId, HierarchyFrameDataView.columnGcMemory));
    }

    /// <summary>根据计数器名称划分大类排序序号（渲染、内存、物理、音频/其他）。</summary>
    private static int CounterSortGroup(string name)
    {
        if (name.IndexOf("Triangle", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Vertic", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Batch", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Draw", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("SetPass", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Shadow", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Skinned", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Render", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Buffer", StringComparison.OrdinalIgnoreCase) >= 0) return 0;

        if (name.IndexOf("Memory", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("GC", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Bytes", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Texture", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Mesh", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Material", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Object Count", StringComparison.OrdinalIgnoreCase) >= 0) return 1;

        if (name.IndexOf("Body", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Bodies", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Contact", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Overlap", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Physics", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Raycast", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Trigger", StringComparison.OrdinalIgnoreCase) >= 0) return 2;

        return 3;
    }

    /// <summary>返回计数器分类的中文标签。</summary>
    private static string CounterGroupLabel(string name)
    {
        return CounterSortGroup(name) switch
        {
            0 => "渲染",
            1 => "内存/资源",
            2 => "物理",
            _ => "其他"
        };
    }

    /// <summary>按计数器名称语义格式化为字节、数量或小数。</summary>
    private static string FormatCounterValue(string name, double value)
    {
        bool isByteCounter =
            name.IndexOf("Memory", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Bytes", StringComparison.OrdinalIgnoreCase) >= 0 ||
            name.IndexOf("Allocated In Frame", StringComparison.OrdinalIgnoreCase) >= 0;

        if (isByteCounter) return FormatBytes((long)Math.Round(value));
        if (name.IndexOf("Time", StringComparison.OrdinalIgnoreCase) >= 0) return $"{value:F2}";
        if (Math.Abs(value - Math.Round(value)) < 0.001) return FormatCount((long)Math.Round(value));
        return $"{value:F2}";
    }

    /// <summary>计算升序样本中指定分位（0~1）的值。</summary>
    private static double Percentile(List<double> values, double percentile)
    {
        if (values.Count == 0) return 0.0;
        var sorted = values.OrderBy(v => v).ToArray();
        double index = percentile * (sorted.Length - 1);
        int low = (int)Math.Floor(index);
        int high = (int)Math.Ceiling(index);
        if (low == high) return sorted[low];
        return sorted[low] + (sorted[high] - sorted[low]) * (index - low);
    }

    /// <summary>把较大整数格式化为易读的 K / M 计数字符串。</summary>
    private static string FormatCount(long count)
    {
        if (count >= 1_000_000L) return $"{count / 1_000_000.0:F2}M ({count:N0})";
        if (count >= 1_000L) return $"{count / 1_000.0:F1}K ({count:N0})";
        return count.ToString("N0");
    }

    /// <summary>把字节数格式化为易读的 B / KB / MB / GB 字符串。</summary>
    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):F2} MB";
        if (bytes >= 1024L) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes} B";
    }
}
