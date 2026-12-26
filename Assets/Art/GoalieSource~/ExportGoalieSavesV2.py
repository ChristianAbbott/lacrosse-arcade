"""Export edited body poses from Goalie_Save_Library_V2.blend.

From the repository root:
blender -b Assets/Art/GoalieSource~/Goalie_Save_Library_V2.blend --python-exit-code 1 -P Assets/Art/GoalieSource~/ExportGoalieSavesV2.py

Uses the existing GoaliePoseV1 wire format. It deliberately does not bake
the demo stick, arms, ball, root travel or outlet into the runtime body poses.
"""
import bpy
import json
import math
from pathlib import Path
from mathutils import Quaternion, Vector

BONES = ["Pelvis", "Spine", "Neck", "Head", "Thigh_L", "Shin_L", "Foot_L",
         "Thigh_R", "Shin_R", "Foot_R"]
CLIPS = [("Low", 25), ("FiveHole", 24), ("Bounce", 28), ("Rise", 19),
         ("HighStick", 21), ("HighOff", 23), ("HipStick", 23), ("HipOff", 24),
         ("LowOff", 25)]
COUNT = 65

def export():
    scene = bpy.context.scene
    rig = bpy.data.objects["PlayerRig"]
    rest, pose = rig.data.bones, rig.pose.bones
    height = rest["CrownMarker"].head_local.z - rest["Root"].head_local.z
    assert height > 0 and scene.render.fps == 50 and scene.render.fps_base == 1
    assert scene.frame_start == 1 and scene.frame_end == COUNT * len(CLIPS)
    destination = Path(__file__).resolve().parent.parent / "Resources" / "Art"
    entries = []
    max_position_error = max_rotation_error = 0.0
    for index, (name, contact) in enumerate(CLIPS):
        values = []
        first = index * COUNT + 1
        assert scene.timeline_markers.get(name).frame == first, name
        prev = {}
        for frame in range(first, first + COUNT):
            scene.frame_set(frame)
            for n in BONES:
                p, r = pose[n], rest[n]
                d = (p.head - r.head_local) / height
                q = (p.matrix.to_quaternion() @ r.matrix_local.to_quaternion().inverted()).normalized()
                # Match adjacent quaternion hemispheres for deterministic interpolation.
                if n in prev and q.dot(prev[n]) < 0 or n not in prev and q.w < 0:
                    q.negate()
                prev[n] = q.copy()
                # Same basis as GoalieSavesV1/HighHip's original body exporter.
                # This is a bind-relative pose, NOT an absolute world stick target.
                row = [round(x, 8) for x in (d.x, d.z, -d.y, q.x, q.z, -q.y, q.w)]
                assert all(map(math.isfinite, row))
                values.extend(row)
                x, y, z, qx, qy, qz, qw = row
                recovered = r.head_local + height * Vector((x, -z, y))
                rq = (Quaternion((qw, qx, -qz, qy)).normalized() @ r.matrix_local.to_quaternion()).normalized()
                max_position_error = max(max_position_error, (p.head - recovered).length)
                max_rotation_error = max(max_rotation_error, 1 - abs(rq.dot(p.matrix.to_quaternion().normalized())))
        assert len(values) == COUNT * len(BONES) * 7
        entries.append({"contact": contact, "values": values})
        print(name, contact, "samples", COUNT)
    assert max_position_error < 1e-5 and max_rotation_error < 1e-5
    # Keep all three existing Resource paths and their GUIDs so the unchanged
    # GoaliePoseV1 reader can use the approved data without a C# change.
    for file, clips in (("GoalieSavesV1.json", entries[:4]), ("HighHip.json", entries[4:8]),
                        ("GoalieLowOff.json", entries[8:])):
        data = {"version": 1, "bones": BONES, "clips": clips}
        (destination / file).write_text(json.dumps(data, separators=(",", ":"), allow_nan=False) + "\n",
                                        encoding="utf-8")
    print("Round-trip: position", max_position_error, "quaternion", max_rotation_error)
    scene.frame_set(1)

export()
