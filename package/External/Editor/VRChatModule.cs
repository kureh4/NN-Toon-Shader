#if !LILTOON_VRCSDK3_AVATARS && !LILTOON_VRCSDK3_WORLDS && VRC_SDK_VRCSDK3
    #if UDON
        #define LILTOON_VRCSDK3_WORLDS
    #else
        #define LILTOON_VRCSDK3_AVATARS
    #endif
#endif
#if UNITY_EDITOR && (LILTOON_VRCSDK3_AVATARS || LILTOON_VRCSDK3_WORLDS || VRC_SDK_VRCSDK2)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace NNToon.External
{
    //------------------------------------------------------------------------------------------------------------------------------
    // VRChat
    public class VRChatModule : IVRCSDKBuildRequestedCallback, IVRCSDKPreprocessAvatarCallback, IVRCSDKPostprocessAvatarCallback
    {
        public int callbackOrder { get { return 100; } }

        public bool OnBuildRequested(VRCSDKRequestedBuildType requestedBuildType)
        {
            try
            {
                if(requestedBuildType == VRCSDKRequestedBuildType.Avatar)
                {
                    lilEditorParameters.instance.forceOptimize = true;
                }
                else
                {
                    NNToonSetting.SetShaderSettingBeforeBuild(false);
                    EditorApplication.delayCall -= NNToonSetting.SetShaderSettingAfterBuild;
                    EditorApplication.delayCall += NNToonSetting.SetShaderSettingAfterBuild;
                }
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                Debug.Log("[NNToon] OnBuildRequested() failed");
            }
            return true;
        }

        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            NNToonSetting.isOptimize = true;
            try
            {
                NNToonSetting shaderSetting = null;
                NNToonSetting.InitializeShaderSetting(ref shaderSetting);
                var caller = new System.Diagnostics.StackFrame(2, false);
                var callerMethod = caller.GetMethod();
                if(!shaderSetting.isOptimizeInNDMF && callerMethod.DeclaringType.FullName == "nadena.dev.ndmf.ApplyOnPlay") return true;

                var materials = GetMaterialsFromGameObject(avatarGameObject);
                var clips = GetAnimationClipsFromGameObject(avatarGameObject);
                NNToonSetting.SetShaderSettingBeforeBuild(materials, clips);
                lilMaterialUtils.SetupMultiMaterial(materials, clips);
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                Debug.Log("[NNToon] OnPreprocessAvatar() failed");
            }
            NNToonSetting.isOptimize = false;
            return true;
        }

        public bool OnPreprocessAvatars(GameObject[] avatarGameObjects)
        {
            NNToonSetting.isOptimize = true;
            try
            {
                NNToonSetting shaderSetting = null;
                NNToonSetting.InitializeShaderSetting(ref shaderSetting);
                var caller = new System.Diagnostics.StackFrame(2, false);
                var callerMethod = caller.GetMethod();
                if(!shaderSetting.isOptimizeInNDMF && callerMethod.DeclaringType.FullName == "nadena.dev.ndmf.ApplyOnPlay") return true;

                var materials = avatarGameObjects.SelectMany(a => GetMaterialsFromGameObject(a)).ToArray();
                var clips = avatarGameObjects.SelectMany(a => GetAnimationClipsFromGameObject(a)).ToArray();
                NNToonSetting.SetShaderSettingBeforeBuild(materials, clips);
                lilMaterialUtils.SetupMultiMaterial(materials, clips);
            }
            catch(Exception e)
            {
                Debug.LogException(e);
                Debug.Log("[NNToon] OnPreprocessAvatars() failed");
            }
            NNToonSetting.isOptimize = false;
            return true;
        }

        public void OnPostprocessAvatar()
        {
            NNToonSetting.SetShaderSettingAfterBuild();
        }

        private static Material[] GetMaterialsFromGameObject(GameObject gameObject)
        {
            var materials = new List<Material>();
            foreach(var renderer in gameObject.GetComponentsInChildren<Renderer>(true))
            {
                materials.AddRange(renderer.sharedMaterials);
            }
            // sharedMaterials may a Material[null] on Unity 2022.3.22f1 if there is no material on a renderer.
            return materials.Where(m => m != null).ToArray();
        }

        internal static AnimationClip[] GetAnimationClipsFromGameObject(GameObject gameObject)
        {
            var clips = new List<AnimationClip>();

            foreach(var animator in gameObject.GetComponentsInChildren<Animator>(true))
            {
                if(animator.runtimeAnimatorController != null) clips.AddRange(animator.runtimeAnimatorController.animationClips);
            }

            #if LILTOON_VRCSDK3_AVATARS
                foreach(var descriptor in gameObject.GetComponentsInChildren<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true))
                {
                    foreach(var layer in descriptor.specialAnimationLayers)
                    {
                        if(layer.animatorController != null) clips.AddRange(layer.animatorController.animationClips);
                    }
                    if(descriptor.customizeAnimationLayers)
                    {
                        foreach(var layer in descriptor.baseAnimationLayers)
                        {
                            if(layer.animatorController != null) clips.AddRange(layer.animatorController.animationClips);
                        }
                    }
                }
            #elif VRC_SDK_VRCSDK2
                foreach(var descriptor in gameObject.GetComponentsInChildren<VRCSDK2.VRC_AvatarDescriptor>(true))
                {
                    if(descriptor.CustomSittingAnims != null)
                    {
                        var overridesSitting = new List<KeyValuePair<AnimationClip, AnimationClip>>(descriptor.CustomSittingAnims.overridesCount);
                        descriptor.CustomSittingAnims.GetOverrides(overridesSitting);
                        clips.AddRange(overridesSitting.Select(p => p.Key));
                        clips.AddRange(overridesSitting.Select(p => p.Value));
                    }
                    if(descriptor.CustomStandingAnims != null)
                    {
                        var overridesStanding = new List<KeyValuePair<AnimationClip, AnimationClip>>(descriptor.CustomStandingAnims.overridesCount);
                        descriptor.CustomStandingAnims.GetOverrides(overridesStanding);
                        clips.AddRange(overridesStanding.Select(p => p.Key));
                        clips.AddRange(overridesStanding.Select(p => p.Value));
                    }
                }
            #endif

            return clips.ToArray();
        }

        // Debug
        #if LILTOON_VRCSDK3_AVATARS || VRC_SDK_VRCSDK2
            [MenuItem("GameObject/NNToon/[Debug] Generate bug report (VRChat Avatar)", false, 23)]
            public static void GenerateBugReportVRChatAvatar()
            {
                var clips = new List<AnimationClip>();
                #if LILTOON_VRCSDK3_AVATARS
                    foreach(var descriptor in Selection.activeGameObject.GetComponentsInChildren<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>(true))
                    {
                        foreach(var layer in descriptor.specialAnimationLayers)
                        {
                            if(layer.animatorController != null) clips.AddRange(layer.animatorController.animationClips);
                        }
                        if(descriptor.customizeAnimationLayers)
                        {
                            foreach(var layer in descriptor.baseAnimationLayers)
                            {
                                if(layer.animatorController != null) clips.AddRange(layer.animatorController.animationClips);
                            }
                        }
                    }
                #elif VRC_SDK_VRCSDK2
                    foreach(var descriptor in Selection.activeGameObject.GetComponentsInChildren<VRCSDK2.VRC_AvatarDescriptor>(true))
                    {
                        if(descriptor.CustomSittingAnims != null)
                        {
                            var overridesSitting = new List<KeyValuePair<AnimationClip, AnimationClip>>(descriptor.CustomSittingAnims.overridesCount);
                            descriptor.CustomSittingAnims.GetOverrides(overridesSitting);
                            clips.AddRange(overridesSitting.Select(p => p.Key));
                            clips.AddRange(overridesSitting.Select(p => p.Value));
                        }
                        if(descriptor.CustomStandingAnims != null)
                        {
                            var overridesStanding = new List<KeyValuePair<AnimationClip, AnimationClip>>(descriptor.CustomStandingAnims.overridesCount);
                            descriptor.CustomStandingAnims.GetOverrides(overridesStanding);
                            clips.AddRange(overridesStanding.Select(p => p.Key));
                            clips.AddRange(overridesStanding.Select(p => p.Value));
                        }
                    }
                #endif

                NNToonEditorUtils.GenerateBugReport(null, clips, "# VRChat Avatar Debug");
                EditorUtility.DisplayDialog("[Debug] Generate bug report (VRChat Avatar)","Failed to generate bug report.","OK");
            }

            [MenuItem("GameObject/NNToon/[Debug] Generate bug report (VRChat Avatar)", true, 23)]
            public static bool CheckGenerateBugReportVRChatAvatar()
            {
                #if LILTOON_VRCSDK3_AVATARS
                    return Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<VRC.SDK3.Avatars.Components.VRCAvatarDescriptor>() != null;
                #elif VRC_SDK_VRCSDK2
                    return Selection.activeGameObject != null && Selection.activeGameObject.GetComponent<VRCSDK2.VRC_AvatarDescriptor>() != null;
                #endif
            }
        #endif
    }

    // Late, read-only pilot. Do not assume a callback GameObject is an isolated clone.
    public sealed class NNBuildOptimizerAudit : IVRCSDKPreprocessAvatarCallback
    {
        public int callbackOrder { get { return int.MaxValue - 100; } }
        public bool OnPreprocessAvatar(GameObject avatarGameObject)
        {
            try
            {
                if (!avatarGameObject) return true;
                var renderers = avatarGameObject.GetComponentsInChildren<Renderer>(true);
                var mats = renderers.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
                var nn = mats.Where(m => m.shader && m.shader.name == "NN/NNToon Shader").ToArray();
                var optimized = mats.Where(m => m.shader && (m.shader.name == NekoNeko.NNToon.NNOptimizerPlanner.StaticShader || m.shader.name == NekoNeko.NNToon.NNOptimizerPlanner.UnusedShader)).ToArray();
                
                var clips = NekoNeko.NNToon.NNOptimizerPlanner.ProjectClips().Concat(VRChatModule.GetAnimationClipsFromGameObject(avatarGameObject))
                    .Where(c => c).Distinct().ToArray();
                var log = new System.Text.StringBuilder("[NNToon] Build optimizer audit / alpha.42 / read-only");
                int eligible = 0, held = 0;
                log.AppendLine("\nAlready optimized: " + optimized.Length + " / ordinary NN: " + nn.Length);
                log.AppendLine("Build object: name=" + avatarGameObject.name + " / instanceID=" + avatarGameObject.GetInstanceID() + " / scene=" + avatarGameObject.scene.name + " / path=" + avatarGameObject.scene.path + " / persistent=" + EditorUtility.IsPersistent(avatarGameObject));
                log.AppendLine("Preview scene: " + UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(avatarGameObject.scene) + " / active scene: " + (avatarGameObject.scene == UnityEngine.SceneManagement.SceneManager.GetActiveScene()));
                log.AppendLine("Total materials: " + mats.Length + " / Renderers: " + renderers.Length);
                log.AppendLine("Scene context is diagnostic only; not proof of build isolation.");
                foreach (var m in optimized) log.AppendLine("ALREADY OPTIMIZED: " + m.name);
                foreach (var m in nn)
                {
                    bool blocked = renderers.Any(r => r.HasPropertyBlock() && r.sharedMaterials.Contains(m));
                    if (blocked) { held++; log.AppendLine("\nKEEP: " + m.name + " / MaterialPropertyBlock"); continue; }
                    string fiveState = NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(m, true);
                    string normalState = NekoNeko.NNToon.NNOptimizerPlanner.StaticStateError(m, false);
                    var fiveRisks = NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(m, clips, false, true);
                    var normalRisks = NekoNeko.NNToon.NNOptimizerPlanner.ClipRisks(m, clips, false, false);
                    bool five = fiveState == null && fiveRisks.Count == 0;
                    bool normal = five || (normalState == null && normalRisks.Count == 0);
                    if (!five) log.AppendLine("5 FEATURE HOLD: " + m.name + " / " + (fiveState ?? string.Join("; ", fiveRisks.Take(3))));
                    if (!normal) log.AppendLine("NORMAL HOLD: " + m.name + " / " + (normalState ?? string.Join("; ", normalRisks.Take(3))));
                    if (normal)
                    {
                        Material probe = null;
                        try
                        {
                            probe = NekoNeko.NNToon.NNGlobalMaskArrayBuilder.CopyTyped(m, Shader.Find(NekoNeko.NNToon.NNOptimizerPlanner.TargetShader(five)));
                            if (m.GetColor("_Color") != probe.GetColor("_Color") || m.renderQueue != probe.renderQueue ||
                                !new HashSet<string>(m.shaderKeywords).SetEquals(probe.shaderKeywords))
                                throw new InvalidOperationException("Color/queue/keywords mismatch");
                            log.AppendLine("COPY CHECK PASS: " + m.name);
                        }
                        catch (Exception e) { normal = false; log.AppendLine("COPY CHECK FAILED: " + m.name + " / " + e.Message); }
                        finally { if (probe) UnityEngine.Object.DestroyImmediate(probe); }
                    }
                    if (normal)
                    {
                        eligible++;
                        log.AppendLine("\nCANDIDATE: " + m.name + (five ? " / 5 features" : " / RGBA normal"));
                    }
                    else { held++; log.AppendLine("\nKEEP: " + m.name + " / state or animation risk"); }
                }
                log.AppendLine("\nCandidates: " + eligible + " / Held: " + held + " / Clips: " + clips.Length);
                log.AppendLine("No shader, material or renderer writes. Automatic replacement disabled pending build isolation validation.");
                Debug.Log(log.ToString());
            }
            catch (Exception e) { Debug.LogWarning("[NNToon] Build optimizer audit skipped: " + e.Message); }
            return true;
        }
    }
}
#endif
