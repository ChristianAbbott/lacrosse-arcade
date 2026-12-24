"""Bakes the approved V4.1 carries and shots to Assets/Art/Resources/Art/CarryShootV41.json.

Blender 5.x: blender -b -P ArtSource/ExportCarryShootV41.py   (or: python with the bpy module)

One timeline at 60 fps holds six clips, marked in the scene. Every sample has 33 stick and arm values (metres in a level
player frame, +Z forward, right-handed, the same layout as FieldStickV3.json) and 70 body values (10 bones x offset and
turn from rest, the same layout as ForwardV7.json).
Idle and Plant carry the whole body. The moving clips are laid over the V7 cycles in the game, so their body values are
the difference from the V7 cycle at the same point of the step; the leg channels of those are not used at run time.
"""
import bpy, json, math, sys
from pathlib import Path
from mathutils import Quaternion, Vector

ROOT = Path(__file__).resolve().parent.parent
ART = ROOT / "Assets/Art/Resources/Art"
BONES = ["Pelvis", "Spine", "Neck", "Head", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R"]
GAME_HEIGHT = 2.12  # BasePlayerFieldPreview.PreviewHeight
# name, first and last frame, loops, release frame inside the clip, V7 cycle under it, step phase at frame 0, frames per cycle
CLIPS = [
    ("Idle", 1, 52, True, -1, None, 0, 0),
    ("Run", 53, 78, True, -1, "run", 0, 26),
    ("High", 79, 112, True, -1, "run", 0, 34),
    ("Sprint", 113, 138, True, -1, "sprint", 0, 26),
    ("Drive", 139, 246, False, 52, "run", .125, 27),
    ("Plant", 247, 354, False, 52, None, 0, 0),
]


def point(v, scale):
    """Blender (character faces -Y) to the level player frame: physical right, up, forward."""
    return (-v[0] * scale, v[2] * scale, -v[1] * scale)


def main():
    bpy.ops.wm.open_mainfile(filepath=str(ROOT / "ArtSource/Carry_Shoot_V4_1.blend"), use_scripts=False)
    scene, rig = bpy.context.scene, bpy.data.objects["PlayerRig"]
    assert scene.render.fps == 60 and scene.frame_end == 354
    rest = {n: rig.data.bones[n].matrix_local.copy() for n in rig.data.bones.keys()}
    height = rest["CrownMarker"].translation.z - rest["Root"].translation.z
    scale = GAME_HEIGHT / height
    v7 = json.loads((ART / "ForwardV7.json").read_text())

    def cycle(name, phase, bone):
        c = v7[name]
        x = (phase % 1) * c["count"]
        a = min(int(x), c["count"] - 1)
        t = x - a
        i = (a * 10 + bone) * 7
        r, s = c["values"][i:i + 7], c["values"][i + 70:i + 77]
        turn = lambda k: Quaternion((k[6], k[3], k[4], k[5]))
        return Vector(r[:3]).lerp(Vector(s[:3]), t), turn(r).slerp(turn(s), t)

    def stick():
        m = bpy.data.objects["FieldStick"].matrix_world
        top = bpy.data.objects["Top • closed"].matrix_world
        guide = bpy.data.objects["Guide • closed"].matrix_world
        bone = lambda n: rig.matrix_world @ rig.pose.bones[n].head
        free = guide.to_scale().x < .5
        g = bone("Grip_R") if free else guide.translation
        axis = lambda w, k: w.col[k].xyz.normalized()
        out = [point(m.translation, scale), point(axis(m, 2), 1), point(-axis(m, 1), 1), point(top.translation, scale), point(g, scale)]
        out += [point(bone("Forearm_" + s), scale) for s in "LR"] + [point(bone("Hand_" + s), scale) for s in "LR"]
        out.append(point(axis(top, 0), 1))
        out.append((0, 0, 1) if free else point(axis(guide, 0), 1))
        return [x for v in out for x in v]

    def body(base, phase):
        out = []
        for i, n in enumerate(BONES):
            p = rig.pose.bones[n]
            d = (p.head - rest[n].translation) / height
            q = (p.matrix.to_quaternion() @ rest[n].to_quaternion().inverted()).normalized()
            d, q = Vector((d.x, d.z, -d.y)), Quaternion((q.w, q.x, q.z, -q.y))
            if base:
                bd, bq = cycle(base, phase, i)
                d, q = d - bd, (q @ bq.inverted()).normalized()
            if q.w < 0:
                q.negate()
            out += [*d, q.x, q.y, q.z, q.w]
        return out

    clips = []
    for name, first, last, loop, release, base, phase, step in CLIPS:
        sticks, bodies = [], []
        for f in range(first, last + 1):
            scene.frame_set(f)
            sticks += [round(x, 4) for x in stick()]
            bodies += [round(x, 5) for x in body(base, phase + (f - first) / step if base else 0)]
        assert all(map(math.isfinite, sticks + bodies))
        clips.append({"name": name, "count": last - first + 1, "loop": loop, "release": release, "over": base or "",
                      "stick": sticks, "body": bodies})
    out = {"version": 41, "fps": 60, "bones": BONES, "clips": clips}
    (ART / "CarryShootV41.json").write_text(json.dumps(out, separators=(",", ":")) + "\n")


main()
