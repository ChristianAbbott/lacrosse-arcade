"""Blender 4.x: blender -b -t 1 -P export_locomotion.py -- RUN.blend SHUFFLE.blend output.json [version]"""
import bpy, json, sys, math
from pathlib import Path

BONES = ["Pelvis", "Spine", "Neck", "Head", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R"]

def bake(path):
    bpy.ops.wm.open_mainfile(filepath=str(path))
    rig = bpy.data.objects["PlayerRig"]
    scene = bpy.context.scene
    fps = scene.render.fps / scene.render.fps_base
    count = scene.frame_end - scene.frame_start + 1
    crown = rig.data.bones["CrownMarker"].head_local
    origin = rig.data.bones["Root"].head_local
    height = crown.z - origin.z
    assert height > 0
    values = []
    for frame in range(scene.frame_start, scene.frame_end+2):
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        for name in BONES:
            p = rig.pose.bones[name]
            rest = p.bone.matrix_local
            delta = (p.head - rest.translation) / height
            q = (p.matrix.to_quaternion() @ rest.to_quaternion().inverted()).normalized()
            # Canonical source frame: X, up Z, forward -Y.
            # Runtime resolves the physical side after FBX handedness conversion.
            values.extend(round(v, 6) for v in (delta.x, delta.z, -delta.y, q.x, q.z, -q.y, q.w))
    width=len(BONES)*7
    for i in range(len(BONES)):
        a=values[i*7:i*7+7]; b=values[-width+i*7:-width+i*7+7 or None]
        assert max(abs(a[k]-b[k]) for k in range(3))<1e-4
        assert abs(abs(sum(a[k]*b[k] for k in range(3,7)))-1)<1e-4
    assert all(math.isfinite(v) for v in values)
    print(path, count, "frames", fps, "fps", "normalization height", height)
    return {"count":count,"duration":count/fps,"values":values}

args = sys.argv[sys.argv.index("--")+1:]
run, shuffle, output = map(Path, args[:3])
version = int(args[3]) if len(args) > 3 else 1
assert version in (1, 2)
data={"version":version,"bones":BONES,"run":bake(run),"shuffle":bake(shuffle)}
output.write_text(json.dumps(data,separators=(",",":"))+"\n")
