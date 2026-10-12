"""本地参考图 -> image-to-3D 的薄封装。

为什么需要它：官方脚本只接受 --image-url 或 --image-base64（base64 数据本身），
而一张 1.3MB 的图编码后约 1.7MB，超过操作系统命令行长度上限（Windows 约 32K 字符）。
这里改为在 Python 进程内注入 sys.argv，绕开该限制。

用法：
  python gen3d_from_image.py --image <本地图片> --prompt "<描述>" --token <token> ^
      --model 3.0 --generate-type LowPoly --polygon-type quadrilateral ^
      --face-count 30000 --enable-pbr --result-format FBX
"""

import argparse
import base64
import importlib.util
import sys

SKILL = (
    "D:/workbuddy/resources/app.asar.unpacked/resources/plugins/"
    "workbuddy-builtin/skills/buddy-multimodal-generation/scripts/"
    "buddy-multimodal-generation.py"
)


def main():
    p = argparse.ArgumentParser(description="image-to-3D wrapper")
    p.add_argument("--image", required=True, help="本地参考图路径")
    p.add_argument("--prompt", default="", help="可选文字补充描述")
    p.add_argument("--token", required=True)
    p.add_argument("--model", default="3.1", choices=["3.0", "3.1"])
    p.add_argument("--generate-type", default=None,
                   choices=["Normal", "LowPoly", "Geometry", "Sketch"])
    p.add_argument("--polygon-type", default=None,
                   choices=["triangle", "quadrilateral"])
    p.add_argument("--face-count", type=int, default=None)
    p.add_argument("--result-format", default=None,
                   choices=["STL", "USDZ", "FBX"])
    p.add_argument("--enable-pbr", action="store_true")
    p.add_argument("--max-poll-time", type=int, default=600)
    a = p.parse_args()

    with open(a.image, "rb") as f:
        raw = f.read()
    b64 = base64.b64encode(raw).decode("ascii")
    print(f"[INFO] 参考图 {len(raw)} bytes -> base64 {len(b64)} chars", file=sys.stderr)

    argv = [SKILL, "3d", a.prompt,
            "--image-base64", b64,
            "--token", a.token,
            "--model", a.model,
            "--max-poll-time", str(a.max_poll_time)]
    for flag, val in (("--generate-type", a.generate_type),
                      ("--polygon-type", a.polygon_type),
                      ("--result-format", a.result_format)):
        if val:
            argv += [flag, val]
    if a.face_count:
        argv += ["--face-count", str(a.face_count)]
    if a.enable_pbr:
        argv += ["--enable-pbr"]

    sys.argv = argv

    spec = importlib.util.spec_from_file_location("bmgen", SKILL)
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    mod.main()


if __name__ == "__main__":
    main()
