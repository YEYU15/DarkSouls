# 消融噪声生成工具

工具源码：[DissolveNoiseGeneratorWindow.cs](../../../../Assets/Editor/DissolveNoiseGeneratorWindow.cs)。它位于Editor文件夹，只参与编辑器，不加入游戏运行时。

## 1. 从窗口到图片的调用顺序

```text
Unity菜单调用Open
    → GetWindow创建或显示窗口
Unity界面回调OnGUI
    → 编辑分辨率、种子、网格与层数
    → 点击按钮，直接调用Generate
Generate
    → DissolveNoiseData.Generate：计算灰度数组
        → 创建每一层随机网格
        → SamplePeriodic：计算每个像素在各层的平滑插值
        → 加权叠加、归一化并写成0到255
    → 将灰度数组转换为Color32数组
    → Texture2D与EncodeToPNG生成图片字节
    → 写入新文件并导入Unity
    → 配置数据贴图的导入参数
    → 选中生成的图片
```

`Open`由菜单调用；`OnGUI`是Unity的编辑器界面回调；按钮触发后对`Generate`的调用是普通C#调用。数值生成不靠每帧Update执行，生成图片后Shader只负责采样。

## 2. 数值计算怎样复用之前的噪声思路

源码位置：[DissolveNoiseData.Generate与SamplePeriodic](../../../../Assets/Editor/DissolveNoiseGeneratorWindow.cs)。

先用`System.Random(seed)`给周期网格赋0到1的数值。`SamplePeriodic`读取相邻四个格点，将局部坐标经过`t * t * (3 - 2 * t)`平滑，再插值得到像素值。读取下一个格点时用取余循环到另一端，因此函数在U、V方向都能周期重复。

与最初一层噪声相比，这次可以叠加多层：第二层网格数量翻倍、权重减半；下一层继续如此。最后除以总权重，让数值保持在原有范围内，再乘255转成灰度。

这叫平滑值噪声及其多层叠加，并没有调用Perlin Noise。更多细节层能在大块明暗上增加小变化，不表示层数越多越适合所有效果。

## 3. 四个参数怎样影响图片

| 参数 | 用途 |
| --- | --- |
| 分辨率 | 图片像素数，提供128、256、512三个选项 |
| 随机种子 | 改变图案；相同运行环境中相同参数可重复得到相同像素 |
| 基础网格 | 第一层的格点数量，越多时基础图案越细碎 |
| 细节层数 | 1到4层，增加不同尺度的小变化 |

可以从256、20261018、8、3开始。想接近最初的噪声，使用128、20261018、8、1；它与原来脚本采用同类算法，但本工具以自己的参数和输出为准，不把不同运行环境之间的随机实现承诺为完全相同。

## 4. Generate怎样保存并导入

源码位置：[窗口的Generate](../../../../Assets/Editor/DissolveNoiseGeneratorWindow.cs)。

`AssetDatabase.GenerateUniqueAssetPath`为文件选择一个未使用的名字，因此连续生成不会覆盖旧图片。文件位于`Assets/Art/Textures/LearningNoise_种子.png`，重名时Unity会添加编号。工具不会自动替换任何材质的Noise Map。

输出的RGB三个分量相同。导入后关闭sRGB和压缩，设置Repeat、Bilinear并生成Mip Maps，作为灰度控制数据读取。临时Texture2D在finally中销毁，项目中的PNG资产继续保留。

周期函数在贴图两端衔接，并不要求第一列像素与最后一列像素逐个相等：它们是一个完整周期中不同采样位置。

## 5. 在Unity中使用

1. 等待脚本导入并确认Console没有编译错误。
2. 点击`Tools → Shader Learning → Generate Dissolve Noise`。
3. 保持默认参数，点击“生成新的噪声图”。图片生成后，Project窗口应选中它。
4. 将图片拖到S4b材质的`Noise Map`，保持消融进度约0.5，观察缺口分布。
5. 修改种子再生成，比较两个图案；增加细节层数再生成，比较细碎程度。
6. 确认旧噪声图片仍在、旧材质没有被自动修改，新图片的sRGB关闭、Wrap为Repeat。

当前独立Unity引用编译和实际数值类检查通过；Unity窗口按钮、PNG编码导入和材质显示尚未实际运行。已有三层细节图是同一个实际数值类的输出在离线检查中写成PNG，不能据此宣称Unity的整个导出流程已经验证。
