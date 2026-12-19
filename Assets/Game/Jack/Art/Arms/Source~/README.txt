Blender 5 scripts (pip install bpy) that made Resources/TheWayOut/Arms.
 build_rigged_arms.py <l|r> out.fbx : cuts the forearm + hand (skinned, all finger bones, rest pose) out of Jack.fbx
 watch3.py out.fbx no               : adds the smartwatch to rig_r.fbx (RIG_FBX env var) -> arm_right_watch.fbx
 book.py                            : open book
 handpose.py / compose_preview.py / watch_preview.py : pose maths + renders of the book grip and the watch hand, same maths as HandRig.cs
Poses live in Resources/TheWayOut/Arms/hand_poses.json (degrees, per bone: curl, spread, twist), no code change needed to tune them.
Build: build_rigged_arms.py l arm_left_hold.fbx ; build_rigged_arms.py r arm_right_hold.fbx ; build_rigged_arms.py r rig_r.fbx ; RIG_FBX=rig_r.fbx watch3.py arm_right_watch.fbx no
