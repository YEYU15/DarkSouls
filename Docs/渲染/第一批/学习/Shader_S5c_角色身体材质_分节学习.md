# Shader S5c：把消融材质用到人物身上

本课只做一件事：给右侧人物的`mesh1`换上消融材质，其他部位保持原样。

## 1. 先分清三个东西

- **Shader**：决定怎样计算颜色、光照和消融。
- **材质（Material）**：选择一个Shader，并保存它需要的贴图和参数。
- **渲染器（Renderer）**：负责绘制网格，通过材质槽决定使用哪个材质。

这次的关系是：

```text
右侧人物的mesh1
    → SkinnedMeshRenderer的材质槽
    → S5c_C2410Body材质
    → S5b2_DepthNormalsDissolve Shader
```

所以，把新材质放进`mesh1`的材质槽后，这个部位就使用了消融Shader。

## 2. 我具体改了什么

第一步，新建[身体消融材质](../../../../Assets/ShaderLearning/Materials/S5c_C2410Body.mat)，让它使用已有的[S5b2 Shader](../../../../Assets/ShaderLearning/Shaders/S5b2_DepthNormalsDissolve.shader)。这一课没有修改Shader代码。

第二步，把原身体材质中的颜色贴图、底色、平铺和偏移复制到新材质，再沿用前几课的噪声图和消融参数。这样仍然能看到人物原来的身体纹理。

第三步，在独立场景中，把`S5c Right - Body Dissolve/mesh1`的`SkinnedMeshRenderer`材质槽换成`S5c_C2410Body`。其他部位不换，因此不会跟着消融。左侧人物保留原材质效果，方便对照。

我这次直接写入了材质文件和场景中的引用。你在Unity里手动操作时，对应的是：

1. 在Project窗口新建一个Material。
2. 将它的Shader设为`DarkSouls/Learning/S5b2_DepthNormalsDissolve`。
3. 给`Base Map`指定人物原来的身体贴图，给`Noise Map`指定消融噪声图。
4. 选中人物的`mesh1`，把新材质拖到`Skinned Mesh Renderer > Materials > Element 0`。

当前身体原贴图是`c2410_BD_A_9560_1.dds`。原材质没有使用法线贴图或透明裁剪，因此先用已经学过的Shader就够了。

## 3. 人物动起来时会怎样

Unity负责根据骨骼让人物网格变形，Shader继续绘制变形后的表面。噪声按模型UV采样，所以缺口应跟着身体运动。

我给场景中的两个角色配置了独立的[待机控制器](../../../../Assets/ShaderLearning/Animator/S5c_C2410Idle.controller)，进入Play后循环播放待机动作。它只用于观察动画中的材质效果，没有接入战斗。

## 4. 现在怎样验证

1. 打开[练习场景](../../../../Assets/ShaderLearning/Scenes/S5c_C2410BodyDissolve.unity)，进入Play。
2. 在Project窗口选中`S5c_C2410Body`材质。
3. 将`Dissolve Amount`依次调为`0 → 0.5 → 1`。
4. 观察右侧`mesh1`从完整到消失，缺口和余烬是否跟随待机动作。其他部位仍显示是正常的。

右侧身体可能比左侧暗，因为学习Shader的光照比原URP Lit简单。如果缺口后面还有其他衣物，也可能继续看到这些部位。

需要检查阴影和相机数据时，再用Frame Debugger查看`mesh1`的`ShadowCaster`、`DepthNormalsOnly`和`ShadowDissolveForward`，方法沿用前两课。

完成后把进度恢复为`0`，退出Play。材质修改会直接保存，退出Play不会自动撤销。

本批[静态检查](../../../../.workbuddy/validation/shader-s5c/CheckCharacter.cjs)已通过，用户按手动替换mesh1教程反馈“没问题”。后续[身体与装备统一进度](Shader_S5c2_统一消融进度_分节学习.md)单独学习；原敌人场景和原材质保留。
