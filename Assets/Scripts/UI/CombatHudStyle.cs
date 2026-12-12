using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>生成并缓存与《艾尔登法环》图5参考一致的战斗HUD贴图、资源条组件与锁定标记样式。</summary>
internal static class CombatHudStyle
{
    /// <summary>左上角大卢恩八角空框的共享贴图。</summary>
    private static Sprite _greatRuneFrame;
    /// <summary>玩家资源条的带斜切左翼与右端套箍的九宫格金属外框贴图。</summary>
    private static Sprite _playerBarFrame;
    /// <summary>小怪头顶血条的带左右竖直端柱的九宫格金属外框贴图。</summary>
    private static Sprite _enemyBarFrame;
    /// <summary>首领底部长血条的带左右尖翼端饰的九宫格金属外框贴图。</summary>
    private static Sprite _bossBarFrame;
    /// <summary>血条使用的暗绯红纵向立体渐变填充贴图。</summary>
    private static Sprite _healthFill;
    /// <summary>耐力条使用的深森林绿纵向立体渐变填充贴图。</summary>
    private static Sprite _staminaFill;
    /// <summary>扣血或扣耐后停顿收缩的金黄色延迟残影填充贴图。</summary>
    private static Sprite _trailFill;
    /// <summary>填充条右末端的暖白高光切边贴图。</summary>
    private static Sprite _fillEdgeGlow;
    /// <summary>与图5一致的纯白内核加淡冰蓝外晕锁定标记贴图。</summary>
    private static Sprite _lockOnReticle;

    /// <summary>返回左上角大卢恩八角切角空框贴图。</summary>
    internal static Sprite GreatRuneFrame => _greatRuneFrame != null ? _greatRuneFrame : _greatRuneFrame = CreateGreatRuneFrame();

    /// <summary>返回玩家血条与耐力条共用的斜切左翼金属框九宫格贴图。</summary>
    internal static Sprite PlayerBarFrame => _playerBarFrame != null ? _playerBarFrame : _playerBarFrame = CreatePlayerBarFrame();

    /// <summary>返回小怪头顶血条的左右金属端柱九宫格贴图。</summary>
    internal static Sprite EnemyBarFrame => _enemyBarFrame != null ? _enemyBarFrame : _enemyBarFrame = CreateEnemyBarFrame();

    /// <summary>返回首领底部长血条的左右尖翼金属框九宫格贴图。</summary>
    internal static Sprite BossBarFrame => _bossBarFrame != null ? _bossBarFrame : _bossBarFrame = CreateBossBarFrame();

    /// <summary>返回血条的暗绯红纵向立体渐变贴图。</summary>
    internal static Sprite HealthFill => _healthFill != null ? _healthFill : _healthFill = CreateFillStrip(
        "HUD Health Fill",
        new Color32(88, 16, 13, 255),
        new Color32(110, 24, 19, 255),
        new Color32(136, 44, 35, 255),
        new Color32(94, 26, 20, 255));

    /// <summary>返回耐力条的深森林绿纵向立体渐变贴图。</summary>
    internal static Sprite StaminaFill => _staminaFill != null ? _staminaFill : _staminaFill = CreateFillStrip(
        "HUD Stamina Fill",
        new Color32(25, 62, 35, 255),
        new Color32(32, 76, 47, 255),
        new Color32(64, 108, 74, 255),
        new Color32(44, 78, 52, 255));

    /// <summary>返回延迟扣减残影使用的法环暖金黄渐变贴图。</summary>
    internal static Sprite TrailFill => _trailFill != null ? _trailFill : _trailFill = CreateFillStrip(
        "HUD Trail Fill",
        new Color32(154, 124, 42, 255),
        new Color32(192, 160, 62, 255),
        new Color32(216, 186, 86, 255),
        new Color32(148, 120, 42, 255));

    /// <summary>返回填充条末端微弱暖白高光切边贴图。</summary>
    internal static Sprite FillEdgeGlow => _fillEdgeGlow != null ? _fillEdgeGlow : _fillEdgeGlow = CreateFillEdgeGlow();

    /// <summary>返回纯白核心加淡冰蓝外晕的锁定标记贴图。</summary>
    internal static Sprite LockOnReticle => _lockOnReticle != null ? _lockOnReticle : _lockOnReticle = CreateLockOnReticle();

    /// <summary>把现有锁定点Image改成与图5实测尺寸（约13至14逻辑像素）一致的克制纯白冰蓝微光点，并禁用射线拦截。</summary>
    internal static void ApplyLockOnReticle(Image lockDot)
    {
        if (lockDot == null) return;
        lockDot.sprite = LockOnReticle;
        lockDot.type = Image.Type.Simple;
        lockDot.color = new Color(1f, 1f, 1f, 0.92f);
        lockDot.preserveAspect = true;
        lockDot.raycastTarget = false;
        RectTransform rect = lockDot.rectTransform;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(14f, 14f);
    }

    /// <summary>在指定父节点下创建一根玩家资源条（含1:1斜角左翼外框、延迟金黄残影、主填充与末端高光切边）。</summary>
    internal static ResourceBarWidget CreatePlayerBar(Transform parent, string name, float x, float y, float width, float height, Sprite fillSprite)
    {
        return CreateBar(parent, name, x, y, width, height, PlayerBarFrame, fillSprite, 12.2f, 3.4f, 2.5f, 2.9f);
    }

    /// <summary>在指定父节点下创建一根小怪头顶血条（含左右金属端柱外框、延迟金黄残影、主填充与末端高光切边）。</summary>
    internal static ResourceBarWidget CreateEnemyBar(Transform parent, string name, float width, float height)
    {
        return CreateBar(parent, name, 0f, 0f, width, height, EnemyBarFrame, HealthFill, 3.1f, 3.1f, 1.8f, 1.8f);
    }

    /// <summary>在指定父节点下创建一根首领底部居中长血条（含左右尖翼金属框、延迟金黄残影、主填充与末端暖白切边）。</summary>
    internal static ResourceBarWidget CreateBossBar(Transform parent, string name, float x, float y, float width, float height)
    {
        return CreateBar(parent, name, x, y, width, height, BossBarFrame, HealthFill, 11.5f, 7.2f, 2.0f, 2.5f);
    }

    /// <summary>按统一分层创建资源条：最底层金属槽框、中层延迟残影、上层主填充与末端发光切线。</summary>
    private static ResourceBarWidget CreateBar(
        Transform parent, string name, float x, float y, float width, float height,
        Sprite frameSprite, Sprite fillSprite, float insetLeft, float insetRight, float insetTop, float insetBottom)
    {
        Image frame = InventoryPageStyle.AddIcon(parent, name, frameSprite, x, y, width, height);
        frame.type = Image.Type.Sliced;
        frame.preserveAspect = false;
        frame.color = Color.white;

        float innerWidth = Mathf.Max(2f, width - insetLeft - insetRight);
        float innerHeight = Mathf.Max(2f, height - insetTop - insetBottom);

        Image trail = InventoryPageStyle.AddIcon(frame.transform, "TrailFill", TrailFill, insetLeft, insetTop, innerWidth, innerHeight);
        trail.preserveAspect = false;
        trail.type = Image.Type.Filled;
        trail.fillMethod = Image.FillMethod.Horizontal;
        trail.fillOrigin = (int)Image.OriginHorizontal.Left;
        trail.color = Color.white;

        Image fill = InventoryPageStyle.AddIcon(frame.transform, "MainFill", fillSprite, insetLeft, insetTop, innerWidth, innerHeight);
        fill.preserveAspect = false;
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.color = Color.white;

        Image edge = InventoryPageStyle.AddIcon(frame.transform, "FillEdge", FillEdgeGlow, insetLeft, insetTop, 2.5f, innerHeight);
        edge.preserveAspect = false;
        edge.type = Image.Type.Simple;
        edge.color = new Color(1f, 0.96f, 0.90f, 0.94f);

        return new ResourceBarWidget(frame.rectTransform, trail, fill, edge.rectTransform, insetLeft, insetTop, innerWidth, innerHeight);
    }

    /// <summary>生成左上角八边形切角金属空框，复刻未装备大卢恩时的深炭底、灰银双边与上下雕饰微光。</summary>
    private static Sprite CreateGreatRuneFrame()
    {
        const int size = 140;
        return CreateSprite(size, size, "HUD Great Rune Frame", Vector4.zero, (x, y) =>
        {
            float nx = (x / (size - 1f)) * 2f - 1f;
            float ny = (y / (size - 1f)) * 2f - 1f;
            float ax = Mathf.Abs(nx);
            float ay = Mathf.Abs(ny);

            // 八边形距离场：按图5比例切去四角约22%（保留宽阔的上下左右正边），呈现厚重切角方形徽章框。
            float octDist = Mathf.Max(Mathf.Max(ax, ay), (ax + ay) * 0.675f);
            float edge = 0.95f - octDist;
            if (edge < -0.02f) return Color.clear;

            float alphaMask = Mathf.SmoothStep(-0.015f, 0.015f, edge);
            float grain = HashGrain(x, y);

            // 外缘暗影、主古铜灰银亮边、内槽暗线与次级细边。
            float outerRim = Mathf.Exp(-Mathf.Pow((edge - 0.026f) / 0.016f, 2f));
            float innerGroove = Mathf.Exp(-Mathf.Pow((edge - 0.056f) / 0.013f, 2f));
            float innerRim = Mathf.Exp(-Mathf.Pow((edge - 0.082f) / 0.014f, 2f));

            // 上下两边的中点微雕装饰，还原参考图八角框顶部与底部的细腻花纹。
            float topBottomOrnament = 0f;
            if (ay > 0.78f && ax < 0.34f)
            {
                float ridge = Mathf.Exp(-Mathf.Pow((ay - 0.875f) / 0.025f, 2f));
                float taper = Mathf.SmoothStep(0.34f, 0.04f, ax);
                float centerDiamond = Mathf.Exp(-Mathf.Pow(ax / 0.07f, 2f)) * Mathf.Exp(-Mathf.Pow((ay - 0.865f) / 0.045f, 2f));
                topBottomOrnament = (ridge * taper * 0.55f + centerDiamond * 0.65f);
            }

            // 内底深炭暗色加柔和径向暗角。
            float radial = Mathf.Clamp01(Mathf.Sqrt(nx * nx + ny * ny));
            float baseTone = Mathf.Lerp(0.115f, 0.075f, radial) + grain * 0.012f;
            Color bg = new Color(baseTone * 1.02f, baseTone * 0.97f, baseTone * 0.84f, 0.80f);

            // 合成古铜灰银金属边框，下方和右侧略亮以体现顶光微浮雕感。
            float metalBoost = outerRim * 0.62f + innerRim * 0.28f + topBottomOrnament * 0.42f;
            float bevelBias = ny < 0f ? 1.08f : 0.94f;
            float r = bg.r * (1f - innerGroove * 0.55f) + metalBoost * 0.60f * bevelBias;
            float g = bg.g * (1f - innerGroove * 0.55f) + metalBoost * 0.56f * bevelBias;
            float b = bg.b * (1f - innerGroove * 0.55f) + metalBoost * 0.45f * bevelBias;
            float a = Mathf.Max(bg.a, Mathf.Clamp01(outerRim * 0.98f + innerRim * 0.65f + topBottomOrnament * 0.75f)) * alphaMask;

            return new Color(Mathf.Clamp01(r), Mathf.Clamp01(g), Mathf.Clamp01(b), a);
        });
    }

    /// <summary>生成玩家状态条九宫格金属框：左侧为斜切矛尖金属翼，中段上下为灰银古铜双层边，右侧为垂直套箍。</summary>
    private static Sprite CreatePlayerBarFrame()
    {
        const int width = 256;
        const int height = 56;
        // 纹理按4.48倍纵向超采样（56px纹理高对应12.5逻辑像素），pixelsPerUnit设为448使左端56px斜翼精确呈现为12.5逻辑像素宽。
        var border = new Vector4(56f, 0f, 20f, 0f);
        return CreateSprite(width, height, "HUD Player Bar Frame", border, 448f, (x, y) =>
        {
            float v = y / (height - 1f); // 0=底, 1=顶
            float grain = HashGrain(x, y);

            // 左端斜切矛尖端帽区域 (x: 0..55)
            if (x < 56)
            {
                // 从左下(x=4, v=0.14)斜切到右上(x=49, v=0.92)，与图5的斜角端翼几何一致。
                float slopeT = (x - 4f) / 45f;
                float topEdge = Mathf.Lerp(0.14f, 0.92f, Mathf.Clamp01(slopeT));
                float bottomEdge = 0.08f;

                if (x < 2 || v > topEdge + 0.05f || v < bottomEdge - 0.06f) return Color.clear;

                float distTop = topEdge - v;
                float distBottom = v - bottomEdge;
                float distLeft = (x - 3f) / 56f;
                if (distTop < -0.02f || distBottom < -0.03f || distLeft < -0.02f) return Color.clear;

                float mask = Mathf.SmoothStep(-0.02f, 0.025f, distTop)
                           * Mathf.SmoothStep(-0.025f, 0.025f, distBottom)
                           * Mathf.SmoothStep(-0.015f, 0.02f, distLeft);

                // 右侧内槽交界处(x: 47..55)向中段平滑过渡。
                float slopeRim = Mathf.Exp(-Mathf.Pow((distTop - 0.045f) / 0.045f, 2f));
                float bottomRim = Mathf.Exp(-Mathf.Pow((distBottom - 0.055f) / 0.045f, 2f));
                float rightRidge = Mathf.Exp(-Mathf.Pow((x - 48f) / 3.8f, 2f));

                // 端帽本体为深古铜灰金属，斜棱和底边带灰金高光。
                float metallic = 0.34f + slopeRim * 0.24f + bottomRim * 0.28f + rightRidge * 0.14f + grain * 0.035f;
                // 靠近最右端(x>=50)开始过渡进深暗槽底，与填充条左缘贴合。
                if (x >= 50 && v > 0.22f && v < 0.78f)
                {
                    float slotBlend = Mathf.SmoothStep(50f, 55f, x);
                    Color slot = SampleBarMiddleColumn(v, grain);
                    Color cap = new Color(metallic * 1.04f, metallic * 0.96f, metallic * 0.76f, mask);
                    return Color.Lerp(cap, slot, slotBlend);
                }

                return new Color(
                    Mathf.Clamp01(metallic * 1.05f),
                    Mathf.Clamp01(metallic * 0.97f),
                    Mathf.Clamp01(metallic * 0.76f),
                    mask * 0.98f);
            }

            // 右端垂直金属套箍区域 (x: 236..255)
            if (x >= 236)
            {
                if (x >= 253) return Color.clear;
                if (x < 241) return SampleBarMiddleColumn(v, grain);

                // 套箍微微上下突出(v: 0.04..0.96)，中间形成亮古铜竖棱。
                float vMask = Mathf.SmoothStep(0.01f, 0.06f, v) * Mathf.SmoothStep(0.99f, 0.94f, v);
                float rightFade = Mathf.SmoothStep(253f, 250f, x);
                float ridge = Mathf.Exp(-Mathf.Pow((x - 246.5f) / 3.4f, 2f));
                float edgeDark = Mathf.Exp(-Mathf.Pow((x - 241.5f) / 1.5f, 2f)) * 0.22f;
                float tone = 0.36f + ridge * 0.34f - edgeDark + grain * 0.03f;
                return new Color(
                    Mathf.Clamp01(tone * 1.06f),
                    Mathf.Clamp01(tone * 1.00f),
                    Mathf.Clamp01(tone * 0.80f),
                    vMask * rightFade * 0.98f);
            }

            // 中段可拉伸槽体与上下金属细框
            return SampleBarMiddleColumn(v, grain);
        });
    }

    /// <summary>采样玩家状态条中段垂直截面的颜色：顶暗影、顶灰铜细框、深炭空槽、底亮灰金高光框与底阴影。</summary>
    private static Color SampleBarMiddleColumn(float v, float grain)
    {
        // 底部外暗影
        if (v < 0.06f)
            return new Color(0.08f, 0.06f, 0.04f, Mathf.SmoothStep(0.0f, 0.06f, v) * 0.72f);

        // 下亮金属边框（参考图扫描显示下边框最亮，约 RGB 149,139,112）
        if (v < 0.17f)
        {
            float ridge = 1f - Mathf.Abs((v - 0.115f) / 0.055f);
            float lum = 0.44f + ridge * 0.21f + grain * 0.025f;
            return new Color(lum * 1.05f, lum * 0.98f, lum * 0.78f, 0.98f);
        }

        // 下内槽暗线
        if (v < 0.23f)
            return new Color(0.14f, 0.12f, 0.09f, 0.96f);

        // 内部深炭空槽底（填充条下方）
        if (v < 0.76f)
        {
            float slotShade = Mathf.Lerp(0.11f, 0.075f, (v - 0.23f) / 0.53f) + grain * 0.012f;
            return new Color(slotShade * 1.04f, slotShade * 0.92f, slotShade * 0.78f, 0.88f);
        }

        // 上内槽暗线
        if (v < 0.82f)
            return new Color(0.10f, 0.08f, 0.06f, 0.96f);

        // 上金属细边框（略暗于下边，呈现精致金属凹槽受光）
        if (v < 0.93f)
        {
            float ridge = 1f - Mathf.Abs((v - 0.875f) / 0.055f);
            float lum = 0.34f + ridge * 0.15f + grain * 0.025f;
            return new Color(lum * 1.04f, lum * 0.97f, lum * 0.77f, 0.96f);
        }

        // 顶部外暗影
        return new Color(0.08f, 0.06f, 0.04f, Mathf.SmoothStep(1.0f, 0.93f, v) * 0.65f);
    }

    /// <summary>生成小怪头顶血条九宫格金属框：左右两端为微突垂直古铜端柱，中间为精致细框与深暗空槽。</summary>
    private static Sprite CreateEnemyBarFrame()
    {
        const int width = 256;
        const int height = 40;
        // 纹理按4.444倍超采样（40px纹理高对应9逻辑像素），pixelsPerUnit设为444.44使左右16px端柱精确呈现为3.6逻辑像素宽。
        var border = new Vector4(16f, 0f, 16f, 0f);
        return CreateSprite(width, height, "HUD Enemy Bar Frame", border, 444.44f, (x, y) =>
        {
            float v = y / (height - 1f);
            float grain = HashGrain(x, y);

            // 左右对称微突金属端柱（各约14px纹理宽）
            int distFromEnd = Mathf.Min(x, width - 1 - x);
            if (distFromEnd < 14)
            {
                if (distFromEnd < 2) return Color.clear;
                float endMask = Mathf.SmoothStep(1.5f, 4f, distFromEnd)
                              * Mathf.SmoothStep(0.0f, 0.08f, v)
                              * Mathf.SmoothStep(1.0f, 0.92f, v);
                float pillar = Mathf.Exp(-Mathf.Pow((distFromEnd - 7.5f) / 3.8f, 2f));
                float lum = 0.34f + pillar * 0.24f + grain * 0.025f;
                return new Color(lum * 1.06f, lum * 0.96f, lum * 0.73f, endMask * 0.97f);
            }

            // 中段：比左右端柱略微内收，突出工字金属端头特征
            if (v < 0.08f) return new Color(0.08f, 0.06f, 0.05f, Mathf.SmoothStep(0.02f, 0.08f, v) * 0.65f);
            if (v < 0.22f)
            {
                float lum = 0.34f + grain * 0.02f;
                return new Color(lum * 1.05f, lum * 0.97f, lum * 0.74f, 0.95f);
            }
            if (v < 0.78f)
            {
                float slot = Mathf.Lerp(0.105f, 0.075f, (v - 0.22f) / 0.56f) + grain * 0.01f;
                return new Color(slot * 1.04f, slot * 0.90f, slot * 0.80f, 0.88f);
            }
            if (v < 0.92f)
            {
                float lum = 0.38f + grain * 0.02f;
                return new Color(lum * 1.05f, lum * 0.98f, lum * 0.76f, 0.95f);
            }
            return new Color(0.08f, 0.06f, 0.05f, Mathf.SmoothStep(0.98f, 0.92f, v) * 0.60f);
        });
    }

    /// <summary>生成首领底部长血条九宫格金属框：左端为细长斜切尖刺金属翼，右端为微翘尖尾端托，底边带连续灰银亮棱。</summary>
    private static Sprite CreateBossBarFrame()
    {
        const int width = 256;
        const int height = 48;
        // 纹理按4.174倍超采样（48px纹理高对应11.5逻辑像素），pixelsPerUnit设为417.39使左端48px尖翼与右端36px端饰精确对应11.5px与8.6px。
        var border = new Vector4(48f, 0f, 36f, 0f);
        return CreateSprite(width, height, "HUD Boss Bar Frame", border, 417.39f, (x, y) =>
        {
            float v = y / (height - 1f); // 0=底, 1=顶
            float grain = HashGrain(x, y);

            // 左端斜切尖刺金属翼 (x: 0..47)
            if (x < 48)
            {
                float slopeT = (x - 3f) / 41f;
                float topEdge = Mathf.Lerp(0.14f, 0.90f, Mathf.Clamp01(slopeT));
                float bottomEdge = 0.08f;
                if (x < 2 || v > topEdge + 0.05f || v < bottomEdge - 0.06f) return Color.clear;

                float dt = topEdge - v;
                float db = v - bottomEdge;
                float dl = (x - 2f) / 48f;
                if (dt < -0.02f || db < -0.03f || dl < -0.02f) return Color.clear;

                float mask = Mathf.SmoothStep(-0.02f, 0.025f, dt)
                           * Mathf.SmoothStep(-0.025f, 0.025f, db)
                           * Mathf.SmoothStep(-0.015f, 0.02f, dl);

                float slopeRim = Mathf.Exp(-Mathf.Pow((dt - 0.045f) / 0.045f, 2f));
                float bottomRim = Mathf.Exp(-Mathf.Pow((db - 0.06f) / 0.05f, 2f));
                float tipGlow = Mathf.Exp(-Mathf.Pow((x - 10f) / 8f, 2f)) * 0.14f;
                float innerRidge = Mathf.Exp(-Mathf.Pow((x - 42f) / 3.2f, 2f)) * 0.16f;
                float tone = 0.34f + slopeRim * 0.24f + bottomRim * 0.30f + tipGlow + innerRidge + grain * 0.03f;

                Color cap = new Color(
                    Mathf.Clamp01(tone * 1.04f),
                    Mathf.Clamp01(tone * 0.96f),
                    Mathf.Clamp01(tone * 0.80f),
                    mask * 0.98f);

                if (x >= 43 && v > 0.22f && v < 0.80f)
                {
                    float blend = Mathf.SmoothStep(43f, 47f, x);
                    return Color.Lerp(cap, SampleBossBarMiddleColumn(v, grain), blend);
                }
                return cap;
            }

            // 右端微翘尖尾金属端饰 (x: 220..255)，对照实机图13右端底托延伸并收尖。
            if (x >= 220)
            {
                if (x >= 254) return Color.clear;
                if (x < 226) return SampleBossBarMiddleColumn(v, grain);

                float tailT = (x - 226f) / 27f; // 0=槽尾, 1=右尖端
                // 上缘从槽顶(0.84)快速下收到微翘尖尾(0.28)，底缘贴平0.08微微上抬至0.14。
                float topEdge = Mathf.Lerp(0.86f, 0.22f, Mathf.Pow(Mathf.Clamp01(tailT), 0.72f));
                float bottomEdge = Mathf.Lerp(0.08f, 0.14f, Mathf.Clamp01(tailT));
                // 靠近右端约1/3处保留实机可见的一小截微翘金属饰点
                float finialBump = Mathf.Exp(-Mathf.Pow((tailT - 0.58f) / 0.20f, 2f)) * 0.18f;
                topEdge = Mathf.Max(topEdge, bottomEdge + 0.14f + finialBump);

                float dt = topEdge - v;
                float db = v - bottomEdge;
                if (dt < -0.02f || db < -0.03f) return Color.clear;

                float mask = Mathf.SmoothStep(-0.02f, 0.025f, dt)
                           * Mathf.SmoothStep(-0.025f, 0.025f, db)
                           * Mathf.SmoothStep(254f, 250f, x);

                float topRim = Mathf.Exp(-Mathf.Pow((dt - 0.045f) / 0.045f, 2f));
                float bottomRim = Mathf.Exp(-Mathf.Pow((db - 0.06f) / 0.05f, 2f));
                float joinRidge = Mathf.Exp(-Mathf.Pow((x - 227f) / 2.6f, 2f)) * 0.20f;
                float tone = 0.36f + topRim * 0.20f + bottomRim * 0.30f + joinRidge + grain * 0.03f;

                return new Color(
                    Mathf.Clamp01(tone * 1.05f),
                    Mathf.Clamp01(tone * 0.97f),
                    Mathf.Clamp01(tone * 0.81f),
                    mask * 0.98f);
            }

            return SampleBossBarMiddleColumn(v, grain);
        });
    }

    /// <summary>采样首领长血条中段垂直截面：极细上暗灰框、深暗半透明空槽与贯穿整条的亮灰银金属底托。</summary>
    private static Color SampleBossBarMiddleColumn(float v, float grain)
    {
        if (v < 0.06f)
            return new Color(0.06f, 0.05f, 0.04f, Mathf.SmoothStep(0.0f, 0.06f, v) * 0.72f);

        // 下亮灰银金属底边（图13像素扫描约 RGB 140,121,106）
        if (v < 0.19f)
        {
            float ridge = 1f - Mathf.Abs((v - 0.125f) / 0.065f);
            float lum = 0.44f + ridge * 0.22f + grain * 0.022f;
            return new Color(lum * 1.05f, lum * 0.96f, lum * 0.82f, 0.98f);
        }

        // 下内暗线
        if (v < 0.24f)
            return new Color(0.10f, 0.09f, 0.07f, 0.96f);

        // 中央深炭半透明空槽底
        if (v < 0.81f)
        {
            float slot = Mathf.Lerp(0.11f, 0.07f, (v - 0.24f) / 0.57f) + grain * 0.01f;
            return new Color(slot * 1.02f, slot * 0.94f, slot * 0.84f, 0.86f);
        }

        // 上内暗线
        if (v < 0.86f)
            return new Color(0.09f, 0.08f, 0.06f, 0.94f);

        // 极细上灰铜边框（比底边内敛，突出底部托条结构）
        if (v < 0.94f)
        {
            float lum = 0.34f + grain * 0.02f;
            return new Color(lum * 1.03f, lum * 0.95f, lum * 0.82f, 0.92f);
        }

        return new Color(0.06f, 0.05f, 0.04f, Mathf.SmoothStep(1.0f, 0.94f, v) * 0.55f);
    }

    /// <summary>生成资源条内部纵向立体渐变贴图，中下区域略亮以复刻图5的圆润金属槽光泽。</summary>
    private static Sprite CreateFillStrip(string name, Color topColor, Color midColor, Color highlightColor, Color bottomColor)
    {
        const int width = 32;
        const int height = 32;
        return CreateSprite(width, height, name, Vector4.zero, (x, y) =>
        {
            float v = y / (height - 1f); // 0=底, 1=顶
            float grain = HashGrain(x, y) * 0.018f;
            Color c;
            if (v < 0.24f)
                c = Color.Lerp(bottomColor, highlightColor, v / 0.24f);
            else if (v < 0.58f)
                c = Color.Lerp(highlightColor, midColor, (v - 0.24f) / 0.34f);
            else
                c = Color.Lerp(midColor, topColor, (v - 0.58f) / 0.42f);

            return new Color(
                Mathf.Clamp01(c.r + grain),
                Mathf.Clamp01(c.g + grain * 0.85f),
                Mathf.Clamp01(c.b + grain * 0.75f),
                1f);
        });
    }

    /// <summary>生成填充条右末端约2逻辑像素宽的暖白亮线切边贴图，右缘锐利收齐、向左极短柔和过渡（对齐调研报告图13特征）。</summary>
    private static Sprite CreateFillEdgeGlow()
    {
        const int width = 16;
        const int height = 32;
        return CreateSprite(width, height, "HUD Fill Edge Glow", Vector4.zero, 100f, (x, y) =>
        {
            float u = x / (width - 1f);
            float v = y / (height - 1f);
            float vFade = Mathf.SmoothStep(0f, 0.08f, v) * Mathf.SmoothStep(1f, 0.92f, v);
            float hGlow = Mathf.Pow(u, 4.2f) * Mathf.SmoothStep(1f, 0.90f, u);
            float brightCore = Mathf.Exp(-Mathf.Pow((u - 0.86f) / 0.11f, 2f));
            float a = Mathf.Clamp01((hGlow * 0.55f + brightCore * 0.96f) * vFade);
            return new Color(1f, 0.96f, 0.90f, a);
        });
    }

    /// <summary>生成与图5实机像素测量一致的克制小锁定光点：紧凑纯白核心加柔和窄圈淡冰蓝晕，去除夸张十字芒刺。</summary>
    private static Sprite CreateLockOnReticle()
    {
        const int size = 64;
        return CreateSprite(size, size, "HUD LockOn Reticle", Vector4.zero, 100f, (x, y) =>
        {
            float nx = (x / (size - 1f)) * 2f - 1f;
            float ny = (y / (size - 1f)) * 2f - 1f;
            float r = Mathf.Sqrt(nx * nx + ny * ny);
            if (r >= 0.96f) return Color.clear;

            // 紧凑纯白核心（对应14×14尺寸下约4.2px直径纯白光点）
            float core = 1f - Mathf.SmoothStep(0.16f, 0.31f, r);
            // 紧贴白核外围的窄圈淡冰蓝柔光晕，迅速衰减到透明，不抢夺战斗画面视线
            float innerHalo = Mathf.Exp(-Mathf.Pow(r / 0.34f, 2f));
            float outerHalo = Mathf.Exp(-Mathf.Pow(r / 0.50f, 2f)) * Mathf.SmoothStep(0.96f, 0.42f, r);

            Color haloColor = new Color(0.60f, 0.76f, 1.0f, 1f);
            Color finalRgb = Color.Lerp(haloColor, Color.white, Mathf.Clamp01(core * 1.2f + innerHalo * 0.20f));
            float alpha = Mathf.Clamp01(core + innerHalo * 0.52f + outerHalo * 0.24f);
            return new Color(finalRgb.r, finalRgb.g, finalRgb.b, alpha);
        });
    }

    /// <summary>按确定性坐标哈希生成轻微材质纹理起伏，不依赖随机种子。</summary>
    private static float HashGrain(int x, int y)
    {
        return (((x * 1877 + y * 5147 + x * y * 157) & 0xFF) / 255f) - 0.5f;
    }

    /// <summary>创建隐藏于存档的运行时程序化贴图与按指定pixelsPerUnit缩放九宫格切片边缘的Sprite。</summary>
    private static Sprite CreateSprite(int width, int height, string name, Vector4 border, Func<int, int, Color> paint)
    {
        return CreateSprite(width, height, name, border, 100f, paint);
    }

    /// <summary>创建隐藏于存档的运行时程序化贴图与自定义每单位像素密度的Sprite。</summary>
    private static Sprite CreateSprite(int width, int height, string name, Vector4 border, float pixelsPerUnit, Func<int, int, Color> paint)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            pixels[y * width + x] = paint(x, y);
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}

/// <summary>驱动单根战斗资源条的主填充、金黄延迟残影与末端发光切边，供玩家血条、耐力条和小怪血条共用。</summary>
internal sealed class ResourceBarWidget
{
    /// <summary>资源条根节点RectTransform。</summary>
    internal readonly RectTransform Root;
    /// <summary>位于主填充下方的延迟金黄残影图。</summary>
    private readonly Image _trailFill;
    /// <summary>实时反映当前数值比例的主填充图。</summary>
    private readonly Image _mainFill;
    /// <summary>跟随主填充右边缘的微亮切边图。</summary>
    private readonly RectTransform _edgeGlow;
    /// <summary>主填充区域距离外框左侧的偏移。</summary>
    private readonly float _insetLeft;
    /// <summary>主填充区域距离外框顶部的偏移。</summary>
    private readonly float _insetTop;
    /// <summary>主填充区域满值时的逻辑宽度。</summary>
    private readonly float _innerWidth;
    /// <summary>主填充区域的高度。</summary>
    private readonly float _innerHeight;
    /// <summary>当前主填充显示比例（0到1）。</summary>
    private float _currentRatio = 1f;
    /// <summary>当前延迟残影显示比例（0到1）。</summary>
    private float _trailRatio = 1f;
    /// <summary>延迟残影开始收缩前的剩余停顿秒数。</summary>
    private float _trailHoldRemaining;
    /// <summary>是否已完成首次数值初始化，首次写入直接对齐不产生残影。</summary>
    private bool _initialized;

    /// <summary>扣减发生后残影保持不动的停顿秒数。</summary>
    private const float TrailHoldSeconds = 0.42f;
    /// <summary>停顿结束后残影每秒收缩的比例速度。</summary>
    private const float TrailCatchupSpeed = 0.65f;
    /// <summary>单帧触发独立停顿残影的最小扣减比例阈值，用于区分受击/翻滚/攻击整段扣减与奔跑逐帧平缓消耗。</summary>
    private const float ChunkDropThreshold = 0.015f;

    /// <summary>保存资源条各层级控件与内槽几何参数。</summary>
    internal ResourceBarWidget(
        RectTransform root, Image trailFill, Image mainFill, RectTransform edgeGlow,
        float insetLeft, float insetTop, float innerWidth, float innerHeight)
    {
        Root = root;
        _trailFill = trailFill;
        _mainFill = mainFill;
        _edgeGlow = edgeGlow;
        _insetLeft = insetLeft;
        _insetTop = insetTop;
        _innerWidth = innerWidth;
        _innerHeight = innerHeight;
    }

    /// <summary>直接将主填充与残影同步到指定比例，不触发延迟收缩。</summary>
    internal void SetImmediate(float ratio)
    {
        float clamped = Mathf.Clamp01(ratio);
        _initialized = true;
        _currentRatio = clamped;
        _trailRatio = clamped;
        _trailHoldRemaining = 0f;
        ApplyVisuals();
    }

    /// <summary>每帧按当前比例更新主填充与延迟残影：数值下降时残影停顿后平滑追赶，上升时直接贴合。</summary>
    internal void UpdateRatio(float ratio, float deltaTime)
    {
        float clamped = Mathf.Clamp01(ratio);
        if (!_initialized)
        {
            SetImmediate(clamped);
            return;
        }

        float drop = _currentRatio - clamped;
        if (drop >= ChunkDropThreshold)
        {
            // 受击、攻击、翻滚等整段扣减：保留高点金黄残影并重置停顿计时。
            if (_trailRatio < _currentRatio) _trailRatio = _currentRatio;
            _trailHoldRemaining = TrailHoldSeconds;
        }
        else if (drop > 0.0001f)
        {
            // 持续奔跑等逐帧微量消耗：若当前没有正在停顿的整段残影，直接同步绿色耐力条，避免整条常驻变黄。
            if (_trailHoldRemaining <= 0f && _trailRatio - _currentRatio < 0.02f)
            {
                _trailRatio = clamped;
            }
        }
        else if (clamped >= _trailRatio)
        {
            _trailRatio = clamped;
            _trailHoldRemaining = 0f;
        }

        _currentRatio = clamped;

        if (_trailRatio > _currentRatio)
        {
            if (_trailHoldRemaining > 0f)
                _trailHoldRemaining = Mathf.Max(0f, _trailHoldRemaining - deltaTime);
            else
                _trailRatio = Mathf.MoveTowards(_trailRatio, _currentRatio, TrailCatchupSpeed * deltaTime);
        }

        ApplyVisuals();
    }

    /// <summary>把当前比例、残影比例与末端高光切线位置写回UI图像组件。</summary>
    private void ApplyVisuals()
    {
        _mainFill.fillAmount = _currentRatio;
        _trailFill.fillAmount = _trailRatio;

        bool showEdge = _currentRatio > 0.008f && _currentRatio < 0.996f;
        _edgeGlow.gameObject.SetActive(showEdge);
        if (showEdge)
        {
            float edgeX = _insetLeft + _innerWidth * _currentRatio - _edgeGlow.sizeDelta.x * 0.88f;
            _edgeGlow.anchoredPosition = new Vector2(edgeX, -_insetTop);
            _edgeGlow.sizeDelta = new Vector2(_edgeGlow.sizeDelta.x, _innerHeight);
        }
    }
}
