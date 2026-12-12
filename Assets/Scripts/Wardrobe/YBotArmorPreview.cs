using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>将背包或验收面板选择的四件护甲绑定到玩家骨骼，并更新身体遮盖。</summary>
internal sealed class YBotArmorPreview : MonoBehaviour
{
    /// <summary>运行时可读取的护甲与骨架模型引用。</summary>
    private PlayerArmorModels models;

    /// <summary>头盔栏的位置，K22 头盔沿用头骨挂接。</summary>
    private const int HeadSlot = 0;

    /// <summary>胸甲栏的位置，用于计算腰节遮盖。</summary>
    private const int ChestSlot = 1;

    /// <summary>腿甲栏的位置，用于计算腰节遮盖。</summary>
    private const int LegsSlot = 3;

    /// <summary>每个装备栏的可选来源，第一个选项会卸下当前装备。</summary>
    private static readonly string[] KitChoices = { "卸下", "K21", "K22", "K23", "K24", "K25" };

    /// <summary>混搭示例的套装编号，分别对应头盔、胸甲、手套和腿甲。</summary>
    private static readonly string[] ExampleKits = { "K25", "K22", "K23", "K24" };

    /// <summary>试装 FBX 的装备网格名，与面板装备栏顺序一致。</summary>
    private static readonly string[] SlotNames = { "Head", "Chest", "Gloves", "Legs" };

    /// <summary>面板上的装备栏名称。</summary>
    private static readonly string[] SlotLabels = { "头盔", "胸甲", "手套", "腿甲" };

    /// <summary>每栏当前穿戴的套装编号。空值表示该栏未装备。</summary>
    private readonly string[] equipped = new string[4];

    /// <summary>已创建的装备网格。键包含装备栏和套装编号，重复穿戴时复用。</summary>
    private readonly Dictionary<(int Slot, string Kit), GameObject> parts = new();

    /// <summary>对应胸甲、手套和腿甲的三个身体分区。</summary>
    private readonly GameObject[] body = new GameObject[3];

    /// <summary>包含所有身体分区的对象，穿戴身体装备时启用。</summary>
    private GameObject bodyGroup;

    /// <summary>胸甲与腿甲共用的腰节。单件穿戴时应用收窄形态。</summary>
    private SkinnedMeshRenderer bodyWaist;

    /// <summary>跨套胸甲和腿甲之间露出的腰部使用深色，作为护甲内衬。</summary>
    private MaterialPropertyBlock waistLining;

    /// <summary>场景中原有的两片 YBot 身体渲染器。</summary>
    private SkinnedMeshRenderer[] originalBody;

    /// <summary>原始身体渲染器的启用状态，卸下身体装备后恢复。</summary>
    private bool[] originalBodyEnabled;

    /// <summary>本次试装绑定到场景玩家的网格副本，退出时释放。</summary>
    private readonly List<Mesh> runtimeMeshes = new();

    /// <summary>挂在玩家大腿骨上的两个共用碰撞体，穿戴带 Cloth 的胸甲时启用。</summary>
    private CapsuleCollider[] capeColliders;

    /// <summary>K25 腰带用两条大腿和两条小腿挡住布面，卸下腿甲时关闭专用的小腿碰撞体。</summary>
    private CapsuleCollider[] legRibbonColliders;

    /// <summary>被试装的玩家 Animator，K22 头盔通过它查找头骨。</summary>
    private Animator wearer;

    /// <summary>玩家原有的动画剔除模式，卸下最后一件身体护甲时恢复。</summary>
    private AnimatorCullingMode originalCullingMode;

    /// <summary>原始 YBot 模型根物体，用于计算装备绑定矩阵。</summary>
    private Transform reference;

    /// <summary>按名称索引的原始 YBot 骨骼，用于重建绑定姿势。</summary>
    private Dictionary<string, Transform> bindBones;

    /// <summary>按名称索引的玩家实时骨骼，用于驱动装备变形。</summary>
    private Dictionary<string, Transform> liveBones;

#if UNITY_EDITOR
    /// <summary>显示四个装备栏的当前来源。选中不同来源时直接替换该栏。</summary>
    internal static void Draw(Animator wearer, ref YBotArmorPreview preview)
    {
        GUILayout.Label("玩家装备混搭");
        if (GUILayout.Button("试穿混搭示例"))
        {
            preview ??= Create(wearer);
            preview.EquipExample();
        }

        for (int slot = 0; slot < SlotNames.Length; slot++)
        {
            GUILayout.Label(SlotLabels[slot]);
            string current = preview == null ? null : preview.equipped[slot];
            int currentChoice = current == null ? 0 : System.Array.IndexOf(KitChoices, current);
            int choice = GUILayout.Toolbar(currentChoice, KitChoices);
            if (choice == currentChoice)
                continue;

            preview ??= Create(wearer);
            preview.SetEquipped(slot, choice == 0 ? null : KitChoices[choice]);
        }
    }

    /// <summary>依照示例搭配，为四个装备栏分别穿戴一件装备。</summary>
    internal void EquipExample()
    {
        for (int slot = 0; slot < ExampleKits.Length; slot++)
            SetEquipped(slot, ExampleKits[slot]);
    }

#endif

    /// <summary>创建试装对象，连接 YBot 的原始与实时骨骼，并准备共用身体分区。</summary>
    internal static YBotArmorPreview Create(Animator wearer)
    {
        var existing = wearer.GetComponentInChildren<YBotArmorPreview>();
        if (existing != null) return existing;

        var models = Resources.Load<PlayerArmorModels>("PlayerArmorModels");
        var model = models.bodyReference;
        var source = models.kits[1];
        var templates = source.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .ToDictionary(renderer => renderer.name);
        var original = wearer.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(renderer => renderer.name is "Alpha_Surface" or "Alpha_Joints")
            .ToDictionary(renderer => renderer.name);

        var root = new GameObject("玩家护甲");
        root.transform.SetParent(wearer.transform, false);
        var preview = root.AddComponent<YBotArmorPreview>();
        preview.models = models;
        preview.wearer = wearer;
        preview.originalCullingMode = wearer.cullingMode;
        preview.reference = model.transform;
        preview.bindBones = YBotBones(model.transform);
        preview.liveBones = YBotBones(wearer.transform);
        preview.originalBody = new[] { original["Alpha_Surface"], original["Alpha_Joints"] };
        preview.originalBodyEnabled = preview.originalBody.Select(renderer => renderer.enabled).ToArray();

        preview.bodyGroup = new GameObject("YBot 身体分区");
        preview.bodyGroup.transform.SetParent(root.transform, false);
        var parent = preview.bodyGroup.transform;
        preview.CreateRenderer(templates["BodyBase"], source.transform, parent);
        preview.bodyWaist = preview.CreateRenderer(templates["BodyWaist"], source.transform, parent);
        preview.waistLining = new MaterialPropertyBlock();
        preview.waistLining.SetColor("_Color", new Color(.085f, .092f, .105f));
        for (int slot = ChestSlot; slot <= LegsSlot; slot++)
        {
            var renderer = preview.CreateRenderer(templates["Body" + SlotNames[slot]], source.transform, parent);
            preview.body[slot - ChestSlot] = renderer.gameObject;
        }
        preview.bodyGroup.SetActive(false);
        return preview;
    }

    /// <summary>读取套装编号对应的试装 FBX。K22 同时提供共用身体分区。</summary>
    private GameObject LoadKit(string kit) => kit switch
    {
        "K21" => models.kits[0],
        "K22" => models.kits[1],
        "K23" => models.kits[2],
        "K24" => models.kits[3],
#if UNITY_EDITOR
        "K25" => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/YBot/K25/YBotK25Armor.fbx"),
#endif
        _ => throw new System.ArgumentOutOfRangeException(nameof(kit))
    };

    /// <summary>收集原始模型或实时玩家中的 Mixamo 骨骼。</summary>
    private static Dictionary<string, Transform> YBotBones(Transform model) =>
        model.GetComponentsInChildren<Transform>(true).Where(bone => bone.name.StartsWith("mixamorig:"))
            .ToDictionary(bone => bone.name);

    /// <summary>用原始 YBot 绑定姿势重算矩阵，并把渲染器连接到实时玩家骨骼。</summary>
    private SkinnedMeshRenderer CreateRenderer(SkinnedMeshRenderer template, Transform modelRoot, Transform parent)
    {
        var boneNames = template.bones.Select(bone => bone.name).ToArray();
        var local = modelRoot.worldToLocalMatrix * template.transform.localToWorldMatrix;
        var bindTransform = reference.localToWorldMatrix * local;
        var mesh = Instantiate(template.sharedMesh);
        mesh.bindposes = boneNames.Select(name => bindBones[name].worldToLocalMatrix * bindTransform).ToArray();
        runtimeMeshes.Add(mesh);

        var part = new GameObject(template.name);
        part.transform.SetParent(parent, false);
        part.transform.SetLocalPositionAndRotation((Vector3)local.GetColumn(3), local.rotation);
        part.transform.localScale = local.lossyScale;
        var renderer = part.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        renderer.bones = boneNames.Select(name => liveBones[name]).ToArray();
        renderer.rootBone = liveBones[template.rootBone.name];
        renderer.localBounds = template.localBounds;
        renderer.updateWhenOffscreen = true;
        renderer.sharedMaterials = template.name.StartsWith("Body")
            ? template.sharedMaterials.Select(material =>
                originalBody[material.name == "Alpha_Joints_MAT" ? 1 : 0].sharedMaterial).ToArray()
            : template.sharedMaterials;
        return renderer;
    }

    /// <summary>按装备栏和套装编号读取或创建对应装备。</summary>
    private GameObject GetPart(int slot, string kit)
    {
        if (parts.TryGetValue((slot, kit), out var part))
            return part;

        if (slot == HeadSlot && kit == "K22")
        {
            part = YBotK22HelmetPreview.Create(wearer, models.helmetReference, models.bodyReference);
        }
        else
        {
            var source = LoadKit(kit);
            string name = SlotNames[slot];
            var template = source.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Single(renderer => renderer.name == name);
            part = CreateRenderer(template, source.transform, transform).gameObject;
            part.name = $"{kit} {name}";
            if (slot == ChestSlot)
                CreateChestCloth(source, part.transform);
            if (slot == LegsSlot && kit == "K25")
            {
                var bindModel = Instantiate(source);
                capeColliders ??= new[] { CreateCapeCollider("Left"), CreateCapeCollider("Right") };
                legRibbonColliders = new[] { capeColliders[0], capeColliders[1],
                    CreateCapeCollider("Left", true), CreateCapeCollider("Right", true) };
                foreach (var strip in bindModel.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                             .Where(r => r.name.StartsWith("LegRibbon", System.StringComparison.Ordinal)))
                {
                    var renderer = CreateRenderer(strip, bindModel.transform, transform);
                    renderer.transform.SetParent(part.transform, true);
                    var toModel = bindModel.transform.worldToLocalMatrix * strip.transform.localToWorldMatrix;
                    var heights = strip.gameObject.AddComponent<Cloth>().vertices.Select(v => toModel.MultiplyPoint3x4(v).y).ToArray();
                    ConfigureLegRibbon(renderer.gameObject.AddComponent<Cloth>(), heights, legRibbonColliders);
                }
                bindModel.SetActive(false);
                Destroy(bindModel);
            }
        }

        part.SetActive(false);
        parts.Add((slot, kit), part);
        return part;
    }

    /// <summary>为胸甲创建独立的披风和飘带，用绑定模型读取各自的 Cloth 粒子。</summary>
    private void CreateChestCloth(GameObject source, Transform chest)
    {
        var bindModel = Instantiate(source);
        var templates = bindModel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        foreach (var cape in templates.Where(renderer => renderer.name.StartsWith("Cape", System.StringComparison.Ordinal)))
            CreateCape(bindModel.transform, chest, cape);

        foreach (var ribbon in templates.Where(renderer => renderer.name.StartsWith("Ribbon", System.StringComparison.Ordinal)))
            CreateRibbon(bindModel.transform, chest, ribbon);

        bindModel.SetActive(false);
        Destroy(bindModel);
    }

    /// <summary>把披风接到胸甲和玩家骨骼上，按自身长度设置固定区和活动范围。</summary>
    private void CreateCape(Transform modelRoot, Transform chest, SkinnedMeshRenderer bindCape)
    {
        var renderer = CreateRenderer(bindCape, modelRoot, transform);
        renderer.transform.SetParent(chest, true);

        // 各套披风保留各自的贴图和裁剪，披风表面使用较低的光滑度突出织纹。
        var fabric = new MaterialPropertyBlock();
        fabric.SetFloat("_GlossMapScale", .35f);
        fabric.SetFloat("_Glossiness", .20f);
        fabric.SetFloat("_BumpScale", 1.12f);
        renderer.SetPropertyBlock(fabric);

        // Play 中刚创建的 Cloth 粒子使用绑定网格的坐标。先转换到角色直立坐标，再读取高度。
        var toCharacter = modelRoot.worldToLocalMatrix * bindCape.transform.localToWorldMatrix;
        var heights = bindCape.gameObject.AddComponent<Cloth>().vertices
            .Select(vertex => toCharacter.MultiplyPoint3x4(vertex).y).ToArray();

        float top = heights.Max();
        float bottom = heights.Min();
        // 短披肩随胸甲轻摆。下摆较长的披风才使用较大的活动范围。
        float travelScale = Mathf.Clamp((top - bottom) / 1.4f, .25f, 1f) * (.32f / .42f);
        var cloth = renderer.gameObject.AddComponent<Cloth>();
        cloth.coefficients = heights.Select(height =>
        {
            float belowShoulders = Mathf.InverseLerp(top, bottom, height);
            float freedom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.20f, .90f, belowShoulders));
            float hemFreedom = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.60f, 1f, freedom));
            return new ClothSkinningCoefficient { maxDistance = (.36f * freedom + .06f * hemFreedom) * travelScale };
        }).ToArray();
        cloth.useGravity = true;
        cloth.useTethers = true;
        cloth.damping = .46f;
        cloth.stretchingStiffness = .97f;
        cloth.bendingStiffness = .86f;
        cloth.friction = .25f;
        cloth.worldVelocityScale = .51f;
        cloth.worldAccelerationScale = .46f;
        cloth.useContinuousCollision = 1f;
        cloth.clothSolverFrequency = 90f;
        capeColliders ??= new[] { CreateCapeCollider("Left"), CreateCapeCollider("Right") };
        cloth.capsuleColliders = capeColliders;
    }

    /// <summary>将独立的 K25 飘带挂到胸甲下，并用 FBX 中的释放比例设置 Cloth 固定区。</summary>
    private void CreateRibbon(Transform modelRoot, Transform chest, SkinnedMeshRenderer template)
    {
        var renderer = CreateRenderer(template, modelRoot, chest);
        var cloth = renderer.gameObject.AddComponent<Cloth>();
        bool reachesLegs = template.name is "Ribbon005" or "Ribbon006";
        float maxTravel = reachesLegs ? .18f : .12f;

        // Cloth 会合并贴图接缝上的顶点。用绑定位置把释放比例对应到合并后的粒子。
        var vertices = template.sharedMesh.vertices;
        var release = template.sharedMesh.uv2;
        var particles = template.gameObject.AddComponent<Cloth>().vertices;
        cloth.coefficients = particles.Select(particle =>
        {
            int closest = 0;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < vertices.Length; i++)
            {
                float distance = (vertices[i] - particle).sqrMagnitude;
                if (distance >= nearest)
                    continue;
                closest = i;
                nearest = distance;
            }

            return new ClothSkinningCoefficient { maxDistance = maxTravel * release[closest].x };
        }).ToArray();
        cloth.useGravity = true;
        cloth.useTethers = true;
        cloth.damping = reachesLegs ? .42f : .46f;
        cloth.stretchingStiffness = .94f;
        cloth.bendingStiffness = reachesLegs ? .54f : .62f;
        cloth.friction = .28f;
        cloth.worldVelocityScale = reachesLegs ? .46f : .32f;
        cloth.worldAccelerationScale = reachesLegs ? .45f : .30f;
        cloth.useContinuousCollision = 1f;
        cloth.clothSolverFrequency = 90f;
        if (reachesLegs)
            cloth.capsuleColliders = capeColliders;
    }

    /// <summary>固定腰带最上方的缝线，中段到末端逐渐放开，使用腿部碰撞体阻挡自由端。</summary>
    internal static void ConfigureLegRibbon(Cloth cloth, float[] heights, CapsuleCollider[] legs)
    {
        float top = heights.Max(), bottom = heights.Min();
        cloth.coefficients = heights.Select(y =>
        {
            float depth = Mathf.InverseLerp(top, bottom, y);
            float release = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.10f, .95f, depth));
            return new ClothSkinningCoefficient { maxDistance = (top - bottom) * .46f * release };
        }).ToArray();
        cloth.useGravity = true;
        cloth.useTethers = true;
        cloth.stretchingStiffness = .97f;
        cloth.bendingStiffness = .27f;
        cloth.damping = .34f;
        cloth.friction = .28f;
        cloth.worldVelocityScale = .38f;
        cloth.worldAccelerationScale = .32f;
        cloth.useContinuousCollision = 1f;
        cloth.clothSolverFrequency = 60f;
        cloth.capsuleColliders = legs;
    }

    /// <summary>按绑定姿势建立随腿骨运动的布料碰撞体。大腿沿用披风的膝部挡面，小腿覆盖胫甲。</summary>
    private CapsuleCollider CreateCapeCollider(string side, bool shin = false)
    {
        string thighName = "mixamorig:" + side + (shin ? "Leg" : "UpLeg");
        var thigh = bindBones[thighName];
        var knee = bindBones["mixamorig:" + side + (shin ? "Foot" : "Leg")];
        var axis = thigh.InverseTransformPoint(knee.position);
        var shape = new GameObject((shin ? "试装胫甲碰撞 " : "试装披风碰撞 ") + side) { layer = 2 };
        shape.transform.SetParent(liveBones[thighName], false);
        shape.transform.SetLocalPositionAndRotation(
            axis * (shin ? .46f : .81f) + thigh.InverseTransformVector(reference.forward * (shin ? .012f : .03f)),
            Quaternion.FromToRotation(Vector3.up, axis));
        var capsule = shape.AddComponent<CapsuleCollider>();
        capsule.radius = axis.magnitude * (shin ? .16f : .19f);
        capsule.height = axis.magnitude * (shin ? .68f : .34f) + capsule.radius * 2f;
        capsule.isTrigger = true;
        capsule.excludeLayers = ~0;
        capsule.layerOverridePriority = 100;
        return capsule;
    }

    /// <summary>替换指定栏的装备。套装编号为空时卸下该栏，并更新身体遮盖。</summary>
    internal void SetEquipped(int slot, string kit)
    {
        var next = kit == null ? null : GetPart(slot, kit);
        if (equipped[slot] != null)
            parts[(slot, equipped[slot])].SetActive(false);

        equipped[slot] = kit;
        if (next != null)
            next.SetActive(true);

        if (slot == ChestSlot || slot == LegsSlot)
        {
            var cloths = next == null ? System.Array.Empty<Cloth>() : next.GetComponentsInChildren<Cloth>();
            bool hasLegRibbons = equipped[LegsSlot] == "K25";
            if (capeColliders != null)
                foreach (var collider in capeColliders)
                    collider.enabled = hasLegRibbons || (equipped[ChestSlot] != null &&
                        parts[(ChestSlot, equipped[ChestSlot])].GetComponentInChildren<Cloth>() != null);
            if (legRibbonColliders != null)
                for (int i = 2; i < legRibbonColliders.Length; i++)
                    legRibbonColliders[i].enabled = hasLegRibbons;

            foreach (var cloth in cloths)
                cloth.ClearTransformMotion();
        }

        UpdateBody();
    }

    /// <summary>按当前身体装备更新分区显隐和腰节变形，头盔由头盔栏单独控制。</summary>
    private void UpdateBody()
    {
        bool wearingArmor = false;
        for (int slot = ChestSlot; slot <= LegsSlot; slot++)
        {
            bool wearing = equipped[slot] != null;
            body[slot - ChestSlot].SetActive(!wearing);
            wearingArmor |= wearing;
        }
        bool wearingChest = equipped[ChestSlot] != null;
        bool wearingLegs = equipped[LegsSlot] != null;
        bool wearingBoth = wearingChest && wearingLegs;
        bool mixedWaist = wearingBoth && equipped[ChestSlot] != equipped[LegsSlot];
        // 同套护甲由原有内衬盖住腰部。跨套时用收窄的深色腰节衔接不同腰线。
        bodyWaist.gameObject.SetActive(!wearingBoth || mixedWaist);
        bodyWaist.SetBlendShapeWeight(0, wearingChest || wearingLegs ? 100f : 0f);
        bodyWaist.SetPropertyBlock(mixedWaist ? waistLining : null);
        for (int i = 0; i < originalBody.Length; i++)
            originalBody[i].enabled = originalBodyEnabled[i] && !wearingArmor;
        bodyGroup.SetActive(wearingArmor);
        // 穿上胸甲、手套或腿甲会隐藏原身体。即使护甲可见，Animator 仍可能剔除骨骼更新，导致角色定在原地。
        wearer.cullingMode = wearingArmor ? AnimatorCullingMode.AlwaysAnimate : originalCullingMode;
    }

    /// <summary>恢复原身体并释放试装网格和挂在玩家头骨下的 K22 头盔。</summary>
    private void OnDestroy()
    {
        if (wearer != null) wearer.cullingMode = originalCullingMode;
        if (legRibbonColliders != null)
            for (int i = 2; i < legRibbonColliders.Length; i++)
                if (legRibbonColliders[i] != null) Destroy(legRibbonColliders[i].gameObject);
        for (int i = 0; i < originalBody.Length; i++)
            if (originalBody[i] != null)
                originalBody[i].enabled = originalBodyEnabled[i];

        foreach (var mesh in runtimeMeshes)
            Destroy(mesh);

        if (capeColliders != null)
            foreach (var collider in capeColliders)
                if (collider != null)
                    Destroy(collider.gameObject);

        if (parts.TryGetValue((HeadSlot, "K22"), out var helmet) && helmet != null)
            Destroy(helmet);
    }
}
