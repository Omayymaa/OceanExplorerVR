using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace OceanExplorer.EditorTools
{
    /// <summary>
    /// Animator set-up of the two agents with the Mixamo clips of ThirdParty/Mixamo:
    ///   Driver  : Base "Driving" · Talk layer (head + neck mask, bool Talking)
    ///   Captain : Base "Idle" · Talk layer (head + neck mask, bool Talking) · Gesture layer (right arm mask, trigger Point)
    /// Hands on the wheel / rail, reaching, pointing direction and gaze stay in the agent scripts (IK after the Animator).
    /// </summary>
    public static partial class SimulatorSceneBuilder
    {
        const string MixamoDir = ThirdParty + "/Mixamo";
        const string AnimDir = GenDir + "/Animation";

        /// <summary>Configures the Animator of both agents. Agents whose clips are missing keep the scripted animation.</summary>
        static void SetupAgentAnimators(BoatRig boat)
        {
            EnsureAssetFolder(AnimDir);
            var driving = MixamoClip("Driver_Driving", true);
            var driverTalk = MixamoClip("Driver_Sitting_Talking", true);
            var idle = MixamoClip("Captain_Idle", true);
            var captainTalk = MixamoClip("Captain_Talking", true);
            var pointing = MixamoClip("Captain_Pointing", false);
            var headNeck = Mask("HeadNeck", AvatarMaskBodyPart.Head);
            var rightArm = Mask("RightArm", AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.RightFingers);

            if (driving != null && driverTalk != null)
            {
                Assign(boat.driver, DriverController(driving, driverTalk, headNeck));
                SeatDriver(boat.driver, driving);
            }
            if (idle != null && captainTalk != null && pointing != null)
                Assign(boat.supervisor, CaptainController(idle, captainTalk, pointing, headNeck, rightArm));
        }

        // ------------------------------------------------------------------ clips
        /// <summary>Imports a Mixamo FBX as Humanoid (root baked into the pose) and returns its clip.</summary>
        static AnimationClip MixamoClip(string file, bool loop)
        {
            string path = $"{MixamoDir}/{file}.fbx";
            if (AssetImporter.GetAtPath(path) is not ModelImporter imp)
            {
                Debug.LogWarning($"[Ocean Explorer] Mixamo clip missing: {path}");
                return null;
            }
            if (imp.animationType != ModelImporterAnimationType.Human || imp.clipAnimations.Length == 0 || imp.clipAnimations[0].name != file)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = true;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport(); // takes are only known once the file has been imported as Humanoid

                var defaults = imp.defaultClipAnimations;
                if (defaults.Length == 0)
                {
                    Debug.LogWarning($"[Ocean Explorer] No animation in {path}");
                    return null;
                }
                var clip = defaults[0];
                clip.name = file;
                clip.loopTime = loop;
                clip.loopPose = loop;
                // Bake Into Pose, Based Upon Original: the character stays on its spot
                clip.lockRootRotation = true;
                clip.lockRootHeightY = true;
                clip.lockRootPositionXZ = true;
                clip.keepOriginalOrientation = true;
                clip.keepOriginalPositionY = true;
                clip.keepOriginalPositionXZ = true;
                imp.clipAnimations = new[] { clip };
                imp.SaveAndReimport();
            }
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                if (a is AnimationClip c && c.name == file) return c;
            Debug.LogWarning($"[Ocean Explorer] Clip '{file}' not found in {path}");
            return null;
        }

        // ------------------------------------------------------------------ masks
        static AvatarMask Mask(string name, params AvatarMaskBodyPart[] parts)
        {
            string path = $"{AnimDir}/{name}.mask";
            AssetDatabase.DeleteAsset(path); // recreated on every build: one asset shared by both controllers
            var mask = new AvatarMask();
            for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++)
                mask.SetHumanoidBodyPartActive(p, System.Array.IndexOf(parts, p) >= 0);
            AssetDatabase.CreateAsset(mask, path);
            return mask;
        }

        // ------------------------------------------------------------------ controllers
        static AnimatorController NewController(string name, AnimationClip baseClip, string baseState)
        {
            string path = $"{AnimDir}/{name}.controller";
            AssetDatabase.DeleteAsset(path);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            var sm = ctrl.layers[0].stateMachine;
            sm.defaultState = sm.AddState(baseState);
            sm.defaultState.motion = baseClip;
            return ctrl;
        }

        /// <summary>Adds a masked override layer whose default state is empty (the layer then changes nothing).</summary>
        static AnimatorStateMachine AddMaskedLayer(AnimatorController ctrl, string name, AvatarMask mask, out AnimatorState empty)
        {
            ctrl.AddLayer(name);
            var layers = ctrl.layers;
            int i = layers.Length - 1;
            layers[i].avatarMask = mask;
            layers[i].defaultWeight = 1f;
            layers[i].blendingMode = AnimatorLayerBlendingMode.Override;
            ctrl.layers = layers;
            var sm = ctrl.layers[i].stateMachine;
            empty = sm.AddState("Empty");
            sm.defaultState = empty;
            return sm;
        }

        /// <summary>Talk layer: Empty &lt;-&gt; Talk driven by the bool "Talking".</summary>
        static void AddTalkLayer(AnimatorController ctrl, AnimationClip talk, AvatarMask headNeck)
        {
            ctrl.AddParameter("Talking", AnimatorControllerParameterType.Bool);
            var sm = AddMaskedLayer(ctrl, "Talk", headNeck, out var empty);
            var state = sm.AddState("Talk");
            state.motion = talk;
            var on = empty.AddTransition(state);
            on.hasExitTime = false;
            on.duration = 0.2f;
            on.AddCondition(AnimatorConditionMode.If, 0f, "Talking");
            var off = state.AddTransition(empty);
            off.hasExitTime = false;
            off.duration = 0.3f;
            off.AddCondition(AnimatorConditionMode.IfNot, 0f, "Talking");
        }

        static AnimatorController DriverController(AnimationClip driving, AnimationClip talk, AvatarMask headNeck)
        {
            var ctrl = NewController("Driver", driving, "Driving");
            AddTalkLayer(ctrl, talk, headNeck);
            return ctrl;
        }

        static AnimatorController CaptainController(AnimationClip idle, AnimationClip talk, AnimationClip pointing, AvatarMask headNeck, AvatarMask rightArm)
        {
            var ctrl = NewController("Captain", idle, "Idle");
            AddTalkLayer(ctrl, talk, headNeck);

            // Gesture layer: Empty -> Point on trigger, back to Empty at the end of the clip
            ctrl.AddParameter("Point", AnimatorControllerParameterType.Trigger);
            var sm = AddMaskedLayer(ctrl, "Gesture", rightArm, out var empty);
            var point = sm.AddState("Point");
            point.motion = pointing;
            var go = empty.AddTransition(point);
            go.hasExitTime = false;
            go.duration = 0.2f;
            go.AddCondition(AnimatorConditionMode.If, 0f, "Point");
            var back = point.AddTransition(empty);
            back.hasExitTime = true;
            back.exitTime = 0.9f;
            back.duration = 0.3f;
            return ctrl;
        }

        static void Assign(HumanoidRig rig, AnimatorController ctrl)
        {
            AssetDatabase.SaveAssets();
            var animator = rig != null ? rig.GetComponentInChildren<Animator>(true) : null;
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman)
            {
                Debug.LogWarning($"[Ocean Explorer] {(rig != null ? rig.name : "agent")}: no humanoid Animator, scripted animation kept.");
                return;
            }
            animator.runtimeAnimatorController = ctrl;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.enabled = true;
        }

        // ------------------------------------------------------------------ seat
        /// <summary>
        /// Where the pilot's hips must be, relative to the agent root (driverRoot, on the cabin floor):
        /// on the helm seat bolster (top ≈ floor + 0.76 m, centre z = 0.44 in the cabin, i.e. 0.06 m behind the root).
        /// </summary>
        static readonly Vector3 DriverHipsOnSeat = new Vector3(0f, 0.78f, -0.05f);

        /// <summary>
        /// The Mixamo "Driving" clip is made for a car seat: samples it once, measures where it puts the hips
        /// and moves the model so that they rest on the helm seat. The hands are then put on the wheel by the IK of DriverAgent.
        /// </summary>
        static void SeatDriver(HumanoidRig rig, AnimationClip driving)
        {
            var animator = rig != null ? rig.GetComponentInChildren<Animator>(true) : null;
            var hips = animator != null && animator.enabled ? animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            if (hips == null) return;

            AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(animator.gameObject, driving, 0f);
            AnimationMode.EndSampling();
            Vector3 sampled = hips.position;
            AnimationMode.StopAnimationMode(); // restores the authored pose

            Vector3 target = rig.transform.TransformPoint(DriverHipsOnSeat);
            animator.transform.position += target - sampled;
        }

        static void EnsureAssetFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureAssetFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
    }
}
