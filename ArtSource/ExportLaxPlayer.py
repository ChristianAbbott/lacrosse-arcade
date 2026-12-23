"""Export the lacrosse player and helmet from LaxPlayer_v3.blend into the game.

In Blender: open ArtSource/LaxPlayer_v3.blend, make your changes, SAVE, then open the
Scripting tab, open this file and press Run (the play button). Go back to Unity and it
re-imports by itself.

Safe to change: shapes, sizes, and moving or adding parts inside the Body and Helmet collections.
The goalie's chest protector is the Goalie collection.
Keep: object names, material names, the PlayerRig bones and the three HelmetBind markers.
New body parts need vertex weights (parent them to PlayerRig). New helmet parts do not.
Colours live in Assets/Art/Resources/Art/LaxPlayerPalette.json, not in Blender.
"""
import os
import bpy

here = os.path.dirname(os.path.abspath(bpy.data.filepath)) if bpy.data.filepath else os.getcwd()
out = os.path.normpath(os.path.join(here, "..", "Assets", "Art", "Resources", "Art"))
if not os.path.isdir(out):
    raise RuntimeError("Open ArtSource/LaxPlayer_v3.blend from inside the project first. Not found: " + out)
if bpy.context.object and bpy.context.object.mode != "OBJECT":
    bpy.ops.object.mode_set(mode="OBJECT")


def export(collection, filename, *extra):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in list(bpy.data.collections[collection].all_objects) + list(extra):
        ob.hide_set(False)
        ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, filename), use_selection=True,
                             object_types={"EMPTY", "MESH", "ARMATURE"}, add_leaf_bones=False,
                             bake_anim=False, use_mesh_modifiers=False)


rig = next(o for o in bpy.data.collections["Body"].all_objects if o.type == "ARMATURE")
was = rig.data.pose_position
rig.data.pose_position = "REST"   # a pose left on the rig must not end up in the game
export("Body", "LaxPlayer_v3.fbx")
export("Helmet", "LaxHelmet_v3.fbx")
export("Goalie", "LaxGoalie_v1.fbx", rig)   # the chest protector, on the same skeleton
rig.data.pose_position = was
print("Exported LaxPlayer_v3.fbx, LaxHelmet_v3.fbx and LaxGoalie_v1.fbx to", out)
