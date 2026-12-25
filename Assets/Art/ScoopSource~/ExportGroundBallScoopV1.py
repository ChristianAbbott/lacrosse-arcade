"""From the repository root, run blender -b Assets/Art/ScoopSource~/GroundBallScoop_V1.blend -P Assets/Art/ScoopSource~/ExportGroundBallScoopV1.py.

Rebuild the in-place right-handed samples from the current ground-ball scoop timeline.
Clip ranges, loop flags, contact cues and preview-only travel live in scene["groundball_scoop"].
"""
import json
import math
from pathlib import Path

import bpy

BONES = ["Pelvis", "Spine", "Neck", "Head", "Thigh_L", "Shin_L", "Foot_L", "Thigh_R", "Shin_R", "Foot_R"]


def export(path):
    scene = bpy.context.scene
    rig = bpy.data.objects["PlayerRig"]
    rest = rig.data.bones
    pose = rig.pose.bones
    height = rest["CrownMarker"].head_local.z - rest["Root"].head_local.z
    scale = 2.12 / height

    def point(v):
        return [-v.x * scale, v.z * scale, -v.y * scale]

    def axis(m, column, sign=1):
        v = m.col[column].xyz.normalized() * sign
        return [-v.x, v.z, -v.y]

    def sample_stick():
        pole, top, guide = [bpy.data.objects[n].matrix_world for n in ("FieldStick", "Top • closed", "Guide • closed")]
        values = point(pole.translation) + axis(pole, 2) + axis(pole, 1, -1)
        for side, hand in zip("LR", (top, guide)):
            grip = hand.translation
            assert (pose["Grip_" + side].head - grip).length < .0001, scene.frame_current
            local = pole.inverted() @ grip
            assert math.hypot(local.x, local.y + .0127) < .0001, scene.frame_current
            values += point(grip)
        for bone in ("Forearm_L", "Forearm_R", "Hand_L", "Hand_R"):
            values += point(pose[bone].head)
        return values + axis(top, 0) + axis(guide, 0)

    def sample_body():
        values = []
        for name in BONES:
            p, r = pose[name], rest[name]
            d = (p.head - r.head_local) / height
            q = (p.matrix.to_quaternion() @ r.matrix_local.to_quaternion().inverted()).normalized()
            if q.w < 0:
                q.negate()
            values.extend([d.x, d.z, -d.y, q.x, q.z, -q.y, q.w])
        return values

    entries = []
    assert scene.render.fps == 60 and scene.render.fps_base == 1
    for name, (start, count, loop, contact, seated, _, _) in json.loads(scene["groundball_scoop"]).items():
        stick, body = [], []
        for frame in range(start, start + count):
            scene.frame_set(frame)
            stick.extend(round(x, 6) for x in sample_stick())
            body.extend(round(x, 6) for x in sample_body())
        assert len(stick) == count * 33 and len(body) == count * 70
        entries.append(dict(name=name, count=count, loop=bool(loop), contact=contact, seated=seated, stick=stick, body=body))
    data = dict(version=1, fps=60, bones=BONES, clips=entries)
    path.write_text(json.dumps(data, separators=(",", ":"), allow_nan=False) + "\n", encoding="utf-8")
    print("Ground ball scoop clips exported", len(entries), path)


export(Path(__file__).resolve().parent.parent / "Resources/Art/GroundBallScoopV1.json")
