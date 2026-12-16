using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace DeliveryDash.EditorTools
{
    // Couriers from the free Quaternius pack (CC0) in Assets/DeliveryDash/Resources/Couriers:
    // - import: Generic rig with its own avatar, Idle / Walk / Run loop;
    // - Tools > Delivery Dash > 4 Build courier animators: makes Courier_Male and Courier_Female controllers.
    //   Locomotion is a blend tree by Speed (idle, walk, run), Air plays the jump while Grounded is false.
    public sealed class DDCourierSetup : AssetPostprocessor
    {
        const string Folder = "Assets/DeliveryDash/Resources/Couriers/";

        static bool Ours(string path) { return path.Replace('\\', '/').StartsWith(Folder); }

        void OnPreprocessModel()
        {
            if (!Ours(assetPath)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            m.importCameras = false;
            m.importLights = false;
            m.importAnimation = true;
            m.animationType = ModelImporterAnimationType.Generic;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.optimizeGameObjects = false; // the bag is put on the Torso bone
        }

        void OnPreprocessAnimation()
        {
            if (!Ours(assetPath)) return;
            ModelImporter m = (ModelImporter)assetImporter;
            ModelImporterClipAnimation[] clips = m.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            foreach (ModelImporterClipAnimation c in clips)
            {
                c.loopTime = c.name.EndsWith("_Idle") || c.name.EndsWith("_Walk") || c.name.EndsWith("_Run");
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
            }
            m.clipAnimations = clips;
        }

        [MenuItem("Tools/Delivery Dash/4 Build courier animators")]
        public static void BuildAnimators()
        {
            Build("Courier_Male", Folder + "Male_Casual.fbx", "Man");
            Build("Courier_Female", Folder + "Female_Casual.fbx", "Female");
            AssetDatabase.SaveAssets();
            Debug.Log("DD ANIMATORS BUILT");
        }

        static void Build(string name, string fbx, string prefix)
        {
            AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip idle = Clip(clips, prefix + "_Idle"), walk = Clip(clips, prefix + "_Walk"), run = Clip(clips, prefix + "_Run"), jump = Clip(clips, prefix + "_RunningJump") ?? Clip(clips, prefix + "_Jump");
            if (idle == null || run == null) { Debug.LogError("Delivery Dash: clips not found in " + fbx); return; }

            string path = Folder + name + ".controller";
            AssetDatabase.DeleteAsset(path);
            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });

            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            BlendTree tree;
            AnimatorState move = controller.CreateBlendTreeInController("Locomotion", out tree);
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            if (walk != null) tree.AddChild(walk, 2.5f);
            tree.AddChild(run, 8f);
            machine.defaultState = move;

            AnimatorState air = machine.AddState("Air");
            air.motion = jump != null ? jump : idle;

            AnimatorStateTransition up = move.AddTransition(air);
            up.AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
            up.hasExitTime = false;
            up.duration = 0.1f;
            AnimatorStateTransition down = air.AddTransition(move);
            down.AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
            down.hasExitTime = false;
            down.duration = 0.15f;
            EditorUtility.SetDirty(controller);
        }

        static AnimationClip Clip(AnimationClip[] clips, string end)
        {
            return clips.FirstOrDefault(c => c.name.EndsWith(end));
        }
    }
}
