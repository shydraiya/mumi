# Story characters

## Magistrate

- `Magistrate_Incognito.prefab`: scene model with the original merchant skeleton and Animator.
- `Magistrate_Player.prefab`: playable version of SampleNetworkPlayer, retaining movement, camera, network transform, discovery UI and the existing SampleLocomotion controller (`Speed`). SampleScene spawns it only after the server accepts the magistrate selection. `MaleB_Player.prefab` is the other available character.
- The full original arm/hand/finger geometry and weights are retained. Hands are not independently translated. The robe uses transferred body weights, fitted sleeves and blended leg weights. Hat and shoes follow head/foot bones.
- Covered shirt, straw hat/shoes and upper trouser triangles are masked to prevent overlapping clothing. Original FBX assets are unchanged.
- This is skeletal clothing deformation, without cloth simulation. Large bends and other animation clips may need further garment fitting. The female character is still the previous static draft.

## Authoring

- `Mumi > Rig Magistrate`: rebuild the fitted meshes and both magistrate prefabs; replace the magistrate scene instance while retaining its placement. The female character is untouched.
- `Mumi > Preview Magistrate Animations`: render idle, walk and run at three times each into `Artifacts/Magistrate_Rig_AnimationReview.png`.

## Verification

- Original arm triangle count retained; normalized skin weights and complete bone/bindpose references checked.
- Nine animation poses rendered and visually reviewed; no non-finite or extreme mesh vertices.
- Play-mode host spawned Magistrate_Player with ownership, enabled CharacterController/camera and all four bound skinned renderers.
- CharacterController moved 0.25m; Animator accepted walk/run Speed values 0.57/1. Keyboard input and a second network client were not exercised in this check.
