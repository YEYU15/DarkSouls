"""将骑士装备适配到原始 YBot。命令行按顺序提供项目路径、输出 FBX 和可选的套装编号。"""

import sys
from collections import defaultdict
from fnmatch import fnmatchcase
from math import radians
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

arguments = sys.argv[sys.argv.index("--") + 1:]
project, output = map(Path, arguments[:2])
kit = arguments[2] if len(arguments) == 3 else "K22"
pack = project / "Assets/ThirdParty/IronSpear Content/Cursed_Legion"
donors = {
    "K21": "Old_Knight/Meshes/SKM_K21.fbx",
    "K22": "Dark_Paladin/Meshes/SKM_K22_Full.fbx",
    "K23": "Dark_Deadly_Berserker/Meshes/SKM_k23.fbx",
    "K24": "Cursed_Knight/Meshes/SKM_K24_Full.fbx",
    "K25": "Dark Angel/Meshes/SKM_k25_Full.fbx",
}
bpy.ops.wm.read_factory_settings(use_empty=True)


def import_model(path):
    """返回导入的骨架和网格，保持原始绑定姿势。"""
    old = set(bpy.context.scene.objects)
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=False)
    objects = set(bpy.context.scene.objects) - old
    return next(obj for obj in objects if obj.type == "ARMATURE"), [
        obj for obj in objects if obj.type == "MESH"
    ]


def joints(armature):
    """使用以米为单位的场景坐标读取每个关节。"""
    return {bone.name: armature.matrix_world @ bone.head_local for bone in armature.data.bones}


donor, donor_meshes = import_model(pack / donors[kit])
wearer, wearer_meshes = import_model(project / "Assets/Art/Models/YBot/ybot.fbx")
source = joints(donor)
target = {name.removeprefix("mixamorig:"): point for name, point in joints(wearer).items()}
forward = Vector((0, -1, 0))
mapping = {}
warps = {}


def frame(axis, side):
    """按骨段方向和截面参考方向建立正交坐标。"""
    axis = axis.normalized()
    side = (side - axis * side.dot(axis)).normalized()
    return Matrix((axis, side, axis.cross(side))).transposed()


def segment(source_start, source_end, target_start, target_end, source_side, target_side, width):
    """把原骨段的端点对齐到目标骨段，并调整沿段长度和横截面。"""
    original = source_end - source_start
    aligned = target_end - target_start
    change = frame(aligned, target_side) @ Matrix.Diagonal(
        Vector((aligned.length / original.length, width, width))
    ) @ frame(original, source_side).transposed()
    return Matrix.Translation(target_start) @ change.to_4x4() @ Matrix.Translation(-source_start)


def torso_warp():
    """用胸背宽度和髋部高度把躯干装备放在 YBot 身体周围。"""
    return Matrix.Translation(Vector((0, .016, .042))) @ Matrix.Diagonal(Vector((1.15, 1.23, .974, 1)))


torso = torso_warp()
for name, dest in {
    "pelvis": "Hips", "spine_01": "Spine", "spine_02": "Spine",
    "spine_03": "Spine1", "spine_04": "Spine1", "spine_05": "Spine2",
    "neck_01": "Neck", "neck_02": "Neck", "head": "Head",
}.items():
    mapping[name] = dest
    warps[name] = torso

for suffix, side in (("_l", "Left"), ("_r", "Right")):
    def donor_joint(name):
        return source[name + suffix]

    def wearer_joint(name):
        return target[side + name]

    def assign(names, dest, warp):
        for name in names:
            mapping[name + suffix] = side + dest
            warps[name + suffix] = warp

    # 上臂参考角色正面，避免把肩甲原本朝外的装饰翻到背面。
    upper = segment(donor_joint("upperarm"), donor_joint("lowerarm"),
                    wearer_joint("Arm"), wearer_joint("ForeArm"), forward, forward, 1.10)
    # 前臂以握手平面确定旋转，护腕和掌面在腕部采用相同的截面朝向。
    original_palm_side = donor_joint("index_01") - donor_joint("pinky_01")
    wearer_palm_side = wearer_joint("HandIndex1") - wearer_joint("HandPinky1")
    forearm = segment(donor_joint("lowerarm"), donor_joint("hand"),
                      wearer_joint("ForeArm"), wearer_joint("Hand"),
                      original_palm_side, wearer_palm_side, 1.02)
    palm = segment(donor_joint("hand"), donor_joint("middle_01"),
                   wearer_joint("Hand"), wearer_joint("HandMiddle1"),
                   original_palm_side, wearer_palm_side, 1.28)
    assign(["clavicle"], "Shoulder", torso)
    assign(["upperarm", "upperarm_twist_01", "upperarm_twist_02"], "Arm", upper)
    assign(["lowerarm", "lowerarm_twist_01", "lowerarm_twist_02"], "ForeArm", forearm)
    assign(["hand", "index_metacarpal", "middle_metacarpal", "ring_metacarpal",
            "pinky_metacarpal"], "Hand", palm)

    for finger in ("index", "middle", "ring", "pinky", "thumb"):
        first = "Hand" + finger.title()
        for index in range(1, 4):
            name = f"{finger}_{index:02}"
            start = donor_joint(name)
            end = (donor_joint(f"{finger}_{index + 1:02}") if index < 3
                   else start + (start - donor_joint(f"{finger}_{index - 1:02}")))
            warp = segment(start, end, wearer_joint(first + str(index)),
                           wearer_joint(first + str(index + 1)),
                           original_palm_side, wearer_palm_side, 1.20)
            assign([name], first + str(index), warp)

    thigh = segment(donor_joint("thigh"), donor_joint("calf"),
                    wearer_joint("UpLeg"), wearer_joint("Leg"), forward, forward, 1.16)
    calf = segment(donor_joint("calf"), donor_joint("foot"),
                   wearer_joint("Leg"), wearer_joint("Foot"), forward, forward, 1.13)
    ankle = donor_joint("foot")
    wearer_ankle = wearer_joint("Foot")
    # 只沿世界坐标缩放鞋靴，用踝关节为锚点保留鞋底的朝向。
    foot_scale = Matrix.Diagonal(Vector((1.05, 1.16, 1.24, 1)))
    foot = Matrix.Translation(wearer_ankle) @ foot_scale @ Matrix.Translation(-ankle)
    assign(["thigh", "thigh_twist_01", "thigh_twist_02"], "UpLeg", thigh)
    assign(["calf", "calf_twist_01", "calf_twist_02"], "Leg", calf)
    assign(["foot"], "Foot", foot)
    assign(["ball"], "ToeBase", foot)


SLOTS = {
    "Chest": ["Chest.*", "Shoulders.001", "Torso.001", "Torso.002", "Arm.002", "Arm.003",
              "Arm.004", "ChainMail.001", "ChainMail.002", "Cloack.002"],
    "Gloves": ["Arm.005", "Arm.006", "Arm.007", "Arm.008", "Arm.010", "Arm.011",
               "Arm.012", "Arm.013", "ChainMail.003"],
    "Legs": ["Leg.*", "Torso.005", "ChainMail.004", "ChainMail.005",
             "ChainMail.006", "Clooth.001"],
}


def numbered(prefix, first, last):
    """列出同组网格中的连续编号。"""
    return [f"{prefix}.{index:03d}" for index in range(first, last + 1)]


kit_slots = {
    "K21": {
        "Head": numbered("Head", 1, 6),
        "Chest": ["Chest.*", "Shoulders.*", "Torso.*", "Arm.001", "Chain.001",
                  "Chain.002", "Cloack.*"],
        "Gloves": numbered("Arm", 2, 12) + ["Chain.003"],
        "Legs": ["Legs.*", "Chain.004", "Chain.005", "Chain.006"],
    },
    "K23": {
        "Head": numbered("Head", 1, 4),
        "Chest": ["Chest.*", "Shoulders.*"] + numbered("Arm", 1, 5),
        "Gloves": numbered("Arm", 6, 21) + ["ChainMail.002"],
        "Legs": ["Leg.*", "Torso.*", "ChainMail.003"],
    },
    "K24": {
        "Head": [],
        "Chest": ["Chest.*", "Shoulders.*", "Torso.*"]
                 + numbered("Arms", 1, 3) + numbered("ChainMail", 1, 3),
        "Gloves": numbered("Arms", 4, 10),
        "Legs": ["Legs.*", "Cloth.001"] + numbered("ChainMail", 4, 6),
    },
    "K25": {
        "Head": numbered("Head", 2, 4) + ["Cloack.001"],
        "Chest": ["Chest.*", "Shoulder.*", "Torso.*", "ChainMail.002"]
                 + numbered("Arm", 1, 4) + ["Cloth.007"],
        "Gloves": numbered("Arm", 5, 7) + ["ChainMail.003", "Cloth.001"],
        "Legs": ["Leg.*", "ChainMail.004", "ChainMail.005"] + numbered("Cloth", 10, 11),
    },
}
joined_liners = {"K23": "ChainMail.001", "K24": "ChainMail.007", "K25": "ChainMail.001"}
head_fit = Matrix.Translation(target["Head"] + Vector((0, -.005, .005))) @ (
    Matrix.Scale(1.22, 4) @ Matrix.Translation(-source["head"])
)


def liner_faces(original, include_head=False):
    """按绑定姿势和源权重将跨栏的锁子甲分给各装备栏。"""
    slots = ("Chest", "Gloves", "Legs") + (("Head",) if include_head else ())
    groups = {group.index: group.name for group in original.vertex_groups}
    classifications = []
    for vertex in original.data.vertices:
        height = (original.matrix_world @ vertex.co).z
        scores = dict.fromkeys(slots, 0.0)
        for influence in vertex.groups:
            name = groups[influence.group]
            if include_head and name == "head":
                section = "Head"
            elif name.startswith(("lowerarm", "hand", "thumb", "index", "middle", "ring", "pinky")):
                section = "Gloves"
            elif name.startswith(("thigh", "calf", "foot", "ball")) or (name == "pelvis" and height < 1.10):
                section = "Legs"
            else:
                section = "Chest"
            scores[section] += influence.weight
        classifications.append(max(scores, key=scores.get))
    result = defaultdict(set)
    for face in original.data.polygons:
        section = max(slots, key=lambda name: sum(classifications[i] == name for i in face.vertices))
        result[section].add(face.index)
    return result


def keep_faces(part, indices):
    """只保留指定面的顶点、UV、材质槽与已经映射的蒙皮权重。"""
    editor = bmesh.new()
    editor.from_mesh(part.data)
    bmesh.ops.delete(editor, geom=[face for face in editor.faces if face.index not in indices],
                     context="FACES")
    editor.to_mesh(part.data)
    editor.free()


def mark_fabric_materials(part, suffix="_Fabric"):
    """给实际使用的布料材质槽添加专用名称，供 Unity 导入时映射到双面材质。"""
    for index in sorted({face.material_index for face in part.data.polygons}):
        material = part.data.materials[index]
        name = material.name + suffix
        fabric = bpy.data.materials.get(name)
        if fabric is None:
            fabric = material.copy()
            fabric.name = name
        part.data.materials[index] = fabric


# 三片左肩短飘带绕过肩甲，右肩两片长飘带延伸到腰腿。
# 参数依次是固定端和自由端的深度、下垂过渡范围、旋转轴的深度和高度、旋转角度。
ribbon_profiles = {
    "002": (-.022, .220, -.008, .145, -.032, 1.441, -54),
    "003": (-.060, .215, -.032, .155, -.073, 1.457, -68),
    "004": (.171, .310, .218, .293, 0, 0, 0),
}
long_ribbons = ("005", "006")


def smooth_range(low, high, value):
    """把指定区间映射成首尾变化平滑的 0 到 1。"""
    t = min(1, max(0, (value - low) / (high - low)))
    return t * t * (3 - 2 * t)


def drape_ribbon(position, ribbon):
    """在角色直立的绑定坐标中保留缝线，并把翘起的自由段转向下方。"""
    if ribbon in long_ribbons:
        # 右侧长带保留肩上的缝线。自由段从腰外侧垂下，背侧和侧面各留一条路径。
        back_ribbon = ribbon == "005"
        release = 1 - smooth_range(.92 if back_ribbon else .76, 1.36 if back_ribbon else 1.33, position.z)
        bend = 1 - smooth_range(1.03, 1.35 if back_ribbon else 1.32, position.z)
        shaped = position.copy()
        depth = .22 if back_ribbon else .045
        shaped.y += (depth - shaped.y) * (.78 if back_ribbon else .48) * bend
        shaped.x += (-.365 - shaped.x) * (.24 if back_ribbon else .50) * bend
        return shaped, bend, release

    pin, tip, bend_start, bend_end, pivot_back, pivot_height, angle = ribbon_profiles[ribbon]
    release = smooth_range(pin, tip, position.y)
    bend = smooth_range(bend_start, bend_end, position.y)
    if ribbon == "004":
        # 这根上翘的尖端从布条底部反折出来。沿反折处的高度向下展开。
        shaped = position.copy()
        shaped.z += (1.374 - (position.z - 1.374) * .92 - position.z) * bend
        shaped.y += (.25 - shaped.y) * .55 * bend
        shaped.x += .025 * bend
    else:
        # 另外两根从肩甲前侧绕到后侧。将后段下转，并留出肩甲外侧的空间。
        pivot = Vector((0, pivot_back, pivot_height))
        shaped = pivot + Matrix.Rotation(radians(angle) * bend, 3, "X") @ (position - pivot)
        shaped.x += (.355 - shaped.x) * .25 * bend
    return shaped, bend, release


def fit_mesh(original, is_head=False, face_indices=None, hang_cape=False, ribbon=None, head_liner=False):
    """保留原网格拓扑、材质及 UV，并把拟合后的顶点绑定到 YBot。"""
    copied = bpy.data.objects.new(original.name + "_Fitted", original.data.copy())
    bpy.context.scene.collection.objects.link(copied)
    group_names = {group.index: group.name for group in original.vertex_groups}
    groups = {}
    is_cloak = "cloack" in original.name.lower()
    rigid_head = is_head and not is_cloak
    fit_hood_head = is_head or (kit == "K23" and is_cloak)
    if hang_cape:
        # K23 以切出的胸甲布料为准，兜帽顶点不参与披风长度计算。
        indices = (range(len(original.data.vertices)) if face_indices is None else
                   {index for face in face_indices for index in original.data.polygons[face].vertices})
        heights = [(original.matrix_world @ original.data.vertices[index].co).z for index in indices]
        cape_top, cape_bottom = max(heights), min(heights)
    release_weights = []
    for vertex in original.data.vertices:
        position = original.matrix_world @ vertex.co
        if ribbon is not None:
            position, ribbon_bend, release = drape_ribbon(position, ribbon)
            release_weights.append(release)
        if rigid_head:
            copied.data.vertices[vertex.index].co = head_fit @ position
            if "Head" not in groups:
                groups["Head"] = copied.vertex_groups.new(name="mixamorig:Head")
            groups["Head"].add([vertex.index], 1.0, "REPLACE")
            continue
        fitted = Vector((0, 0, 0))
        mapped = defaultdict(float)
        for group in vertex.groups:
            name = group_names[group.group]
            if group.weight < .00001:
                continue
            warp = head_fit if fit_hood_head and name == "head" else warps[name]
            fitted += (warp @ position) * group.weight
            mapped[mapping[name]] += group.weight
        weight_sum = sum(mapped.values())
        if weight_sum <= 0:
            raise ValueError(f"{original.name} vertex {vertex.index} has no skin weights")
        fitted /= weight_sum
        if head_liner:
            # 后脑的内衬收进兜帽，向颈部和两侧平滑回到原形。
            rear = smooth_range(.02, .07, fitted.y - target["Head"].y)
            follow_head = smooth_range(.55, .95, mapped.get("Head", 0) / weight_sum)
            fitted.y -= .045 * rear * follow_head
        if ribbon is not None:
            # 固定区沿用与肩甲相同的拟合和权重。自由端逐渐改随锁骨和上胸移动。
            fitted = fitted.lerp(torso @ position, ribbon_bend)
            for name in mapped:
                mapped[name] *= 1 - ribbon_bend
            transferred = weight_sum * ribbon_bend
            if ribbon in long_ribbons:
                # 让腰腿旁的自由段跟躯干和髋部移动，抬臂或屈腿时仍有各自的余摆。
                chest = smooth_range(.80, 1.24, position.z)
                mapped["Spine1"] += transferred * chest
                mapped["Hips"] += transferred * (1 - chest)
            else:
                mapped["LeftShoulder"] += transferred * .65
                mapped["Spine1"] += transferred * .35
        if hang_cape and kit == "K25":
            # 胸前围巾在 Cloth 固定区内。减少颈部和肩臂骨骼拉扯外缘的幅度，权重转给上胸。
            collar = (.90 * smooth_range(1.32, 1.43, position.z)
                      * (1 - smooth_range(.015, .145, position.y)))
            moved_to_chest = 0
            for name in mapped:
                if name in ("Neck", "Head", "LeftShoulder", "RightShoulder", "LeftArm", "RightArm",
                            "LeftForeArm", "RightForeArm"):
                    moved = mapped[name] * collar
                    mapped[name] -= moved
                    moved_to_chest += moved
            mapped["Spine1"] += moved_to_chest

            # 下摆收向后背下方，保留上半截轮廓。逐渐把腿骨权重过渡到髋骨。
            below_top = (cape_top - position.z) / (cape_top - cape_bottom)
            drape = min(1, max(0, (below_top - .30) / .50))
            drape = drape * drape * (3 - 2 * drape)
            fitted.y += (.22 - fitted.y) * .73 * drape
            fitted.z += .035 * drape
            for name in mapped:
                mapped[name] *= 1 - drape
            mapped["Hips"] += weight_sum * drape
        elif hang_cape:
            # 布料的肩部与护甲保持贴合，靠近下摆的权重逐渐由上胸及髋骨承接。
            below_top = (cape_top - position.z) / (cape_top - cape_bottom)
            drape = smooth_range(.30, .88, below_top)
            # 短披肩延续上胸的姿势，长披风的下摆减少随腿抬起。
            chest = smooth_range(.86, 1.25, position.z)
            for name in mapped:
                mapped[name] *= 1 - drape
            mapped["Spine1"] += weight_sum * drape * chest
            mapped["Hips"] += weight_sum * drape * (1 - chest)
            fitted.y += max(0, .19 - fitted.y) * .44 * drape * smooth_range(.025, .10, position.y)
        copied.data.vertices[vertex.index].co = fitted
        # 保留贡献最大的四根目标骨骼，与 Unity 试装的四权重设置一致。
        largest = sorted(((name, weight) for name, weight in mapped.items() if weight > 0),
                         key=lambda pair: -pair[1])[:4]
        accepted = sum(weight for _, weight in largest)
        for name, weight in largest:
            if name not in groups:
                groups[name] = copied.vertex_groups.new(name="mixamorig:" + name)
            groups[name].add([vertex.index], weight / accepted, "REPLACE")
    if ribbon is not None:
        # UV0 继续提供贴图坐标。另一个 UV 通道保存每个顶点从缝线到尖端的释放比例。
        release_uv = copied.data.uv_layers.new(name="ClothRelease")
        for loop in copied.data.loops:
            release_uv.data[loop.index].uv = (release_weights[loop.vertex_index], 0)
    if face_indices is not None:
        keep_faces(copied, face_indices)
    if any(label in original.name.lower() for label in ("cloack", "cloth", "clooth")):
        mark_fabric_materials(copied, "_RibbonFabric" if ribbon is not None else "_Fabric")
    copied.data.normals_split_custom_set([(0, 0, 0)] * len(copied.data.loops))
    copied.data.update()
    copied.parent = wearer
    copied.matrix_parent_inverse = wearer.matrix_world.inverted()
    deform = copied.modifiers.new("YBot skin", "ARMATURE")
    deform.object = wearer
    return copied


def merge_slot(name, parts):
    """将同一装备栏的零件合成一个蒙皮渲染器，保留原材质槽。"""
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    merged = parts[0]
    merged.name = name
    merged.data.name = name
    return merged


fitted_slots = []
active_slots = SLOTS if kit == "K22" else kit_slots[kit]
special = None
cuts = {}
if kit in joined_liners:
    special = next(obj for obj in donor_meshes
                   if obj.name.rsplit("_", 1)[-1].lower() == joined_liners[kit].lower())
    # K24 和 K25 的同一片锁子甲延伸到后脑，头部内衬随兜帽穿脱，颈部留给胸甲。
    cuts = liner_faces(special, include_head=kit in ("K24", "K25"))
# K23 的兜帽与披风原来合在一片网格。沿颈部高度取兜帽，其余布料留给胸甲。
hood_cape = None
hood_faces = set()
auxiliary = {}
if kit == "K23":
    hood_cape = next(obj for obj in donor_meshes if obj.name == "SKM_K23_Cloack.001")
    hood_faces = {face.index for face in hood_cape.data.polygons
                  if (hood_cape.matrix_world @ face.center).z >= 1.52}
elif kit == "K24":
    # 资源包已有去披风版和独立披风。分别读取兜帽与披风，避免把原角色的骷髅当作装备。
    for slot, filename in (("Head", "SKM_K24_NoCloth.fbx"), ("Chest", "SKM_K24_Cloack_1.fbx")):
        _, meshes = import_model(pack / "Cursed_Knight/Meshes" / filename)
        auxiliary[slot] = next(obj for obj in meshes if "Cloack." in obj.name)
        # 两次导入同名材质时 Blender 会加数字后缀。恢复原材质名，供 Unity 的 FBX 材质映射使用。
        for index, material in enumerate(auxiliary[slot].data.materials):
            original_name = material.name.split(".", 1)[0]
            auxiliary[slot].data.materials[index] = bpy.data.materials[original_name]

cape_parts = []
for name, patterns in active_slots.items():
    parts = []
    for obj in sorted(donor_meshes, key=lambda item: item.name):
        if not any(fnmatchcase(obj.name.rsplit("_", 1)[-1].lower(), pattern.lower()) for pattern in patterns):
            continue
        if name == "Chest" and "cloack." in obj.name.lower():
            cape_parts.append(fit_mesh(obj, hang_cape=True))
        else:
            parts.append(fit_mesh(obj, is_head=name == "Head"))
    if name in cuts and cuts[name]:
        parts.append(fit_mesh(special, face_indices=cuts[name], head_liner=name == "Head"))
    if name in auxiliary:
        if name == "Chest":
            cape_parts.append(fit_mesh(auxiliary[name], hang_cape=True))
        else:
            parts.append(fit_mesh(auxiliary[name], is_head=True))
    if hood_cape is not None and name in ("Head", "Chest"):
        if name == "Head":
            parts.append(fit_mesh(hood_cape, is_head=True, face_indices=hood_faces))
        else:
            faces = set(range(len(hood_cape.data.polygons))) - hood_faces
            cape_parts.append(fit_mesh(hood_cape, face_indices=faces, hang_cape=True))
    print(kit, name, len(parts), "parts", flush=True)
    fitted_slots.append(merge_slot(name, parts))

# 同一胸甲的整片布料分别导出，每片按自己的高度设置固定区。
for index, cape_part in enumerate(cape_parts):
    fitted_slots.append(merge_slot("Cape" if index == 0 else "Cape" + str(index + 1), [cape_part]))

if kit == "K25":
    # 长披风与五根可摆动的飘带从胸甲分开导出，由 Unity 分别模拟。
    cape = next(obj for obj in donor_meshes if obj.name == "SKM_K25_Cloack.002")
    fitted_slots.append(merge_slot("Cape", [fit_mesh(cape, hang_cape=True)]))
    for ribbon in (*ribbon_profiles, *long_ribbons):
        original = next(obj for obj in donor_meshes if obj.name == "SKM_K25_Cloth." + ribbon)
        fitted_slots.append(merge_slot("Ribbon" + ribbon, [fit_mesh(original, ribbon=ribbon)]))
    # 腰前的两根长带单独模拟，裙片和金属腿甲仍共用原来的蒙皮。
    for ribbon in ("008", "009"):
        original = next(obj for obj in donor_meshes if obj.name == "SKM_K25_Cloth." + ribbon)
        fitted_slots.append(merge_slot("LegRibbon" + ribbon, [fit_mesh(original)]))


def body_sections(mesh):
    """按身体原有的连通网格分区，保持其他部位在穿脱时可见。"""
    neighbors = [[] for _ in mesh.data.vertices]
    for edge in mesh.data.edges:
        left, right = edge.vertices
        neighbors[left].append(right)
        neighbors[right].append(left)
    left = set(range(len(neighbors)))
    sections = defaultdict(set)
    while left:
        stack = [left.pop()]
        island = []
        while stack:
            index = stack.pop()
            island.append(index)
            for neighbor in neighbors[index]:
                if neighbor in left:
                    left.remove(neighbor)
                    stack.append(neighbor)
        center = sum((mesh.matrix_world @ mesh.data.vertices[i].co for i in island),
                     Vector((0, 0, 0))) / len(island)
        if center.z < 1.02:
            section = "BodyLegs"
        elif abs(center.x) > .43:
            # 肘关节、前臂和手部随手套栏一起遮盖。
            section = "BodyGloves"
        elif abs(center.x) < .10 and 1.03 < center.z < 1.20:
            section = "BodyWaist"
        elif center.z < 1.51:
            section = "BodyChest"
        else:
            section = "BodyBase"
        sections[section].update(island)
    return sections


body_slots = []
if kit == "K22":
    separated_body = defaultdict(list)
    for original in wearer_meshes:
        for series, indices in body_sections(original).items():
            part = original.copy()
            part.data = original.data.copy()
            bpy.context.scene.collection.objects.link(part)
            editor = bmesh.new()
            editor.from_mesh(part.data)
            bmesh.ops.delete(editor, geom=[v for v in editor.verts if v.index not in indices], context="VERTS")
            editor.to_mesh(part.data)
            editor.free()
            # 将身体顶点统一写入米制模型坐标，避免 FBX 网格节点二次应用源单位缩放。
            part.data.transform(original.matrix_world)
            part.parent = wearer
            part.matrix_parent_inverse = wearer.matrix_world.inverted()
            part.matrix_basis = Matrix.Identity(4)
            separated_body[series].append(part)

    body_slots = [merge_slot(section, separated_body[section])
                  for section in ("BodyBase", "BodyChest", "BodyGloves", "BodyLegs", "BodyWaist")]
    waist = body_slots[-1]
    waist.shape_key_add(name="Basis", from_mix=False)
    clearance = waist.shape_key_add(name="WaistClearance", from_mix=False)
    # 单穿胸甲或腿甲时，腰节向内收窄，保留上下身体之间的衔接。
    for vertex in clearance.data:
        vertex.co.x *= .65
        vertex.co.y *= .60

bpy.ops.object.select_all(action="DESELECT")
wearer.select_set(True)
for item in fitted_slots + body_slots:
    item.select_set(True)
print("FABRIC_SLOTS", ",".join(sorted({material.name for part in fitted_slots for material in part.data.materials
                                     if material.name.endswith(("_Fabric", "_RibbonFabric"))})), flush=True)
bpy.context.view_layer.objects.active = wearer
output.parent.mkdir(parents=True, exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=str(output), use_selection=True, object_types={"MESH", "ARMATURE"},
    add_leaf_bones=False, bake_anim=False, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF",
)

