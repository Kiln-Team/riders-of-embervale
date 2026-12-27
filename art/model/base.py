"""Make the working blend: the CC0 horse body (quads, 1.27 scale) on the game skeleton with its clips."""
import bpy,sys
from mathutils import Matrix
glb,src,out=sys.argv[sys.argv.index('--')+1:][:3]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=glb)
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
for o in [o for o in bpy.data.objects if o.type=='MESH']: bpy.data.objects.remove(o)
arm.name='WH_Rig'
for m in list(bpy.data.materials): bpy.data.materials.remove(m)
with bpy.data.libraries.load(src) as (f,t): t.objects=['WH_Body','WH_Hair']
for o in t.objects:
    if o is None: continue
    bpy.context.scene.collection.objects.link(o)
    o.data.transform(Matrix.Diagonal((1.27,1.27,1.27,1))@o.matrix_world); o.matrix_world=Matrix.Identity(4)
    for m in list(o.modifiers): o.modifiers.remove(m)
    o.parent=arm; o.matrix_parent_inverse=arm.matrix_world.inverted(); md=o.modifiers.new('Armature','ARMATURE'); md.object=arm
    print(o.name,len(o.data.vertices),len(o.data.polygons),[m.name for m in o.data.materials],[g.name for g in o.vertex_groups if g.name not in arm.data.bones])
for o in list(bpy.data.objects):
    if o.type=='ARMATURE' and o!=arm: bpy.data.objects.remove(o)
for a in bpy.data.actions: a.use_fake_user=True
arm.data.pose_position='REST'
bpy.ops.outliner.orphans_purge(do_recursive=True)
bpy.ops.wm.save_as_mainfile(filepath=out,compress=True)
