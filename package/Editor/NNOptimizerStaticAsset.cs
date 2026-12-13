#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    public sealed class NNOptimizerStaticAsset : ScriptableObject
    {
        public Material source,generated;
        public string sourceHash,buildTarget;
        public bool unusedProfile;
        public bool IsCurrent()
        {
            if(!source || !generated || !generated.shader || generated.shader.name!=NNOptimizerPlanner.TargetShader(source,unusedProfile) ||
                EditorUtility.IsDirty(source) || buildTarget!=EditorUserBuildSettings.activeBuildTarget.ToString())return false;
            string p=AssetDatabase.GetAssetPath(source);
            return !string.IsNullOrEmpty(p) && NNOptimizerPlanner.StaticStateError(source,unusedProfile)==null &&
                AssetDatabase.GetAssetDependencyHash(p).ToString()==sourceHash;
        }
    }

    internal static class NNOptimizerPlanner
    {
        internal const string StaticShader="Hidden/NNToonOptimizerNoRGBANormal";
        internal const string UnusedShader="Hidden/NNToonOptimizerUnusedProfile";
        internal static string TargetShader(bool profile)=>profile?UnusedShader:StaticShader;
        internal static bool SupportsSource(Material m)=>m && m.shader && (m.shader.name==NNGlobalMaskArrayBuilder.OriginalShader ||
            m.shader.name=="Hidden/NNToonOutline" || m.shader.name=="Hidden/NNToonTransparent" ||
            m.shader.name=="Hidden/NNToonTwoPassTransparentOutline");
        internal static string TargetShader(Material m,bool profile)
        {
            if(!SupportsSource(m))return null;
            switch(m.shader.name)
            {
                case "Hidden/NNToonOutline":return profile?"Hidden/NNToonOptimizerOutlineCandidate":null;
                case "Hidden/NNToonTransparent":return profile?"Hidden/NNToonOptimizerTransparentCandidate":null;
                case "Hidden/NNToonTwoPassTransparentOutline":return profile?"Hidden/NNToonOptimizerTwoPassTransparentOutlineCandidate":null;
                default:return TargetShader(profile);
            }
        }
        internal static Material BuildCopy(Material m,bool profile)
        {
            string error=StaticStateError(m,profile);
            if(error!=null)throw new InvalidOperationException(error);
            var target=Shader.Find(TargetShader(m,profile));
            Material copy=null;
            try
            {
                switch(m.shader.name)
                {
                    case "Hidden/NNToonOutline":copy=NNOutlineOptimizerCandidate.Copy(m,target);break;
                    case "Hidden/NNToonTransparent":copy=NNTransparentOptimizerCandidate.Copy(m,target,0);break;
                    case "Hidden/NNToonTwoPassTransparentOutline":copy=NNTransparentOptimizerCandidate.Copy(m,target,1);break;
                    default:copy=NNGlobalMaskArrayBuilder.CopyTyped(m,target);break;
                }
                copy.SetOverrideTag("RenderType",m.GetTag("RenderType",false));
                for(int i=0;i<m.passCount;i++)
                {
                    string p=m.GetPassName(i);
                    if(string.IsNullOrEmpty(p))continue;
                    if(copy.FindPass(p)<0)throw new InvalidOperationException("描画パス非互換: "+p);
                    copy.SetShaderPassEnabled(p,m.GetShaderPassEnabled(p));
                }
                return copy;
            }
            catch{if(copy)Object.DestroyImmediate(copy);throw;}
        }
        internal static readonly string[] ProfileSwitches={"_NNPoiRGBATextureEnabled","_NNPoiRGBAEmissionEnabled","_NNPoiRGBAPBREnabled","_NNGlobalMaskEnabled","_NNEmission3rdEnabled","_NNEmission4thEnabled","_NNPathEnabled","_NNDepthRimEnabled"};
        internal static string StaticStateError(Material m,bool profile=false)
        {
            if(!SupportsSource(m))return "対象外シェーダー";
            string targetName=TargetShader(m,profile);
            if(string.IsNullOrEmpty(targetName))return "この描画方式は未使用機能除外プロファイルのみ対応";
            var target=Shader.Find(targetName);
            if(m.shader.name=="Hidden/NNToonOutline")return NNOutlineOptimizerCandidate.CheckStatic(m,target);
            if(m.shader.name=="Hidden/NNToonTransparent")return NNTransparentOptimizerCandidate.CheckStatic(m,target,0);
            if(m.shader.name=="Hidden/NNToonTwoPassTransparentOutline")return NNTransparentOptimizerCandidate.CheckStatic(m,target,1);
            if(m.GetTag("RenderType",false)!="Opaque")return "Opaque以外は対象外";
            var s=Shader.Find(TargetShader(profile));
            if(!s || !s.isSupported)return "最適化シェーダー非対応";
            if(!m.HasProperty("_NNPoiRGBANormalEnabled") || m.GetFloat("_NNPoiRGBANormalEnabled")!=0f)
                return "RGBA法線が明示的にOFFではありません";
            if(profile)foreach(string p in ProfileSwitches)
                if(!m.HasProperty(p)||m.GetFloat(p)!=0f)return p+" が明示的にOFFではありません";
            if(m.shaderKeywords.Any(k=>!s.keywordSpace.FindKeyword(k).isValid))return "互換性のないキーワード";
            return null;
        }

        internal static bool RelevantBinding(EditorCurveBinding binding)
        {
            string p=binding.propertyName??"";
            // Block any possibly relevant property curve anywhere in the scanned project.
            return p.IndexOf("_NNPoiRGBANormalEnabled",StringComparison.Ordinal)>=0 ||
                p.IndexOf("_NNPoiRGBAEnabled",StringComparison.Ordinal)>=0 ||
                NNNormalArrayBuilder.Properties.Any(n=>p.IndexOf(n,StringComparison.Ordinal)>=0) ||
                "RGBA".Any(c=>p.IndexOf("_NNPoiRGBA"+c+"NormalStrength",StringComparison.Ordinal)>=0);
        }
        internal static List<string> ClipRisks(Material source,IEnumerable<AnimationClip> clips,bool packing=false,bool profile=false)
        {
            var risks=new List<string>();
            bool Relevant(EditorCurveBinding b)=>RelevantBinding(b) || (profile && ProfileBinding(b)) || (packing && NNGlobalMaskArrayBuilder.MaskProperties.Concat(NNGlobalMaskArrayBuilder.AlbedoProperties).Any(n=>(b.propertyName??"").IndexOf(n,StringComparison.Ordinal)>=0));
            foreach(var clip in clips)
            {
                if(!clip)continue;
                foreach(var b in AnimationUtility.GetCurveBindings(clip))
                    if(Relevant(b))risks.Add(clip.name+" / "+b.path+" / "+b.propertyName);
                foreach(var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    if(Relevant(b))risks.Add(clip.name+" / "+b.path+" / "+b.propertyName);
                    foreach(var k in AnimationUtility.GetObjectReferenceCurve(clip,b))
                        if(k.value==source)risks.Add(clip.name+" / 元マテリアルへの差し替え");
                }
            }
            return risks.Distinct().ToList();
        }
        internal static bool ProfileBinding(EditorCurveBinding b)
        {
            string p=b.propertyName??"";
            if(ProfileSwitches.Any(n=>p.IndexOf(n,StringComparison.Ordinal)>=0) || p.IndexOf("_NNGlobalMask",StringComparison.Ordinal)>=0 || p.IndexOf("_NNPath",StringComparison.Ordinal)>=0 || p.IndexOf("_NNDepthRim",StringComparison.Ordinal)>=0)return true;
            return "RGBA".Any(c=>new[]{"AlbedoTex","TextureWeight","EmissionColor","EmissionStrength","Metallic","Smoothness"}.Any(s=>p.IndexOf("_NNPoiRGBA"+c+s,StringComparison.Ordinal)>=0));
        }
        // Scope: serialized AnimationClip assets discoverable by AssetDatabase, not runtime or build-generated curves.
        internal static AnimationClip[] ProjectClips()
        {
            return AssetDatabase.FindAssets("t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(p=>AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()).Distinct().ToArray();
        }
        internal static bool CanStrip(Material source,IEnumerable<AnimationClip> clips,bool profile=false)
        {
            return StaticStateError(source,profile)==null && ClipRisks(source,clips,false,profile).Count==0;
        }

        internal static NNOptimizerStaticAsset SaveStaticCopy(Material source,string path,bool profile=false)
        {
            string error=StaticStateError(source,profile);
            if(error!=null)throw new InvalidOperationException(error);
            if(ClipRisks(source,ProjectClips(),false,profile).Count!=0)throw new InvalidOperationException("関連アニメーションを検出しました。除外できません。");
            string sourcePath=AssetDatabase.GetAssetPath(source);
            if(string.IsNullOrEmpty(sourcePath) || !EditorUtility.IsPersistent(source) || EditorUtility.IsDirty(source))
                throw new InvalidOperationException("元マテリアルを保存してください。");
            if(string.IsNullOrEmpty(path)||!path.StartsWith("Assets/",StringComparison.Ordinal)||!path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Assets内の.matを指定してください。");
            path=AssetDatabase.GenerateUniqueAssetPath(path);
            string infoPath=AssetDatabase.GenerateUniqueAssetPath(path.Substring(0,path.Length-4)+"_Optimizer.asset");
            Material copy=null;NNOptimizerStaticAsset info=null;bool matSaved=false,infoSaved=false;
            try
            {
                copy=BuildCopy(source,profile);
                info=ScriptableObject.CreateInstance<NNOptimizerStaticAsset>();
                info.source=source;info.generated=copy;info.unusedProfile=profile;info.sourceHash=AssetDatabase.GetAssetDependencyHash(sourcePath).ToString();
                info.buildTarget=EditorUserBuildSettings.activeBuildTarget.ToString();
                AssetDatabase.CreateAsset(copy,path);matSaved=true;
                AssetDatabase.CreateAsset(info,infoPath);infoSaved=true;
                AssetDatabase.SaveAssetIfDirty(copy);AssetDatabase.SaveAssetIfDirty(info);
                return info;
            }
            catch
            {
                if(infoSaved)AssetDatabase.DeleteAsset(infoPath);
                if(matSaved)AssetDatabase.DeleteAsset(path);
                throw;
            }
            finally
            {
                if(copy && !EditorUtility.IsPersistent(copy))Object.DestroyImmediate(copy);
                if(info && !EditorUtility.IsPersistent(info))Object.DestroyImmediate(info);
            }
        }
    }

    // Explicit batch workflow. No automatic build hook; source assets are never edited.
    internal sealed class NNOptimizerAuditWindow : EditorWindow
    {
        private GameObject root;
        private string report = "";
        private Vector2 scroll;
        private bool acknowledged;
        private GameObject generatedFor;
        private readonly List<NNOptimizerStaticAsset> batch = new List<NNOptimizerStaticAsset>();
        private const string BatchRoot = "Assets/NN_OptimizerBatch";
        [MenuItem("ねこねこツール/NN - Toon Shader/アバター最適化候補検査")]
        private static void Open()
        {
            var w = GetWindow<NNOptimizerAuditWindow>("NN Optimizer Audit");
            w.root = Selection.activeGameObject;
        }

        private void OnGUI()
        {
            EditorGUI.BeginChangeCheck();
            root = (GameObject)EditorGUILayout.ObjectField("アバター", root, typeof(GameObject), true);
            if (EditorGUI.EndChangeCheck()) { acknowledged = false; generatedFor = null; batch.Clear(); report = ""; }
            EditorGUILayout.HelpBox("候補検査と一括生成は元データを変更しません。適用ボタンのみ選択アバターのRenderer参照を変更します。ビルド生成アニメーションや実描画は別途検証が必要です。", MessageType.Info);
            using (new EditorGUI.DisabledScope(!root))
                if (GUILayout.Button("候補を検査")) Scan();
            using (new EditorGUI.DisabledScope(!CanEditRoot()))
                if (GUILayout.Button("コピー・復元の事前検証（元データ変更なし）")) RoundTrip();
            EditorGUILayout.Space();
            acknowledged = EditorGUILayout.ToggleLeft("静的用途を確認（動的・ビルド生成の変更は保証外）", acknowledged);
            using (new EditorGUI.DisabledScope(!CanEditRoot() || !acknowledged))
                if (GUILayout.Button("候補の最適化コピーを一括生成")) Generate();
            using (new EditorGUI.DisabledScope(!CanEditRoot() || !acknowledged || generatedFor != root || batch.Count == 0))
                if (GUILayout.Button("生成コピーをアバターに適用（Undo対応）")) Apply();
            using (new EditorGUI.DisabledScope(!CanEditRoot()))
                if (GUILayout.Button("一括生成コピーから元に戻す")) Restore();
            EditorGUILayout.LabelField("今回の生成数: " + batch.Count);
            if (string.IsNullOrEmpty(report)) return;
            if (GUILayout.Button("結果をコピー")) EditorGUIUtility.systemCopyBuffer = report;
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static string Evaluate(Material m, AnimationClip[] clips, bool unused)
        {
            string error = NNOptimizerPlanner.StaticStateError(m, unused);
            if (error != null) return error;
            var risks = NNOptimizerPlanner.ClipRisks(m, clips, false, unused);
            if (risks.Count != 0) return "関連アニメーション: " + string.Join("; ", risks.Take(3));
            Material copy = null;
            try
            {
                copy = NNOptimizerPlanner.BuildCopy(m, unused);
                string[] visibility = { "_NNVisibilityEnabled", "_NNVisibilityNormal", "_NNVisibilityMirrorVR",
                    "_NNVisibilityMirrorDesktop", "_NNVisibilityCameraVR", "_NNVisibilityCameraDesktop", "_NNVisibilityScreenshot" };
                if (!m.HasProperty("_Color") || !copy.HasProperty("_Color") || copy.GetColor("_Color") != m.GetColor("_Color") ||
                    visibility.Any(p => m.HasProperty(p) && (!copy.HasProperty(p) || m.GetFloat(p) != copy.GetFloat(p))))
                    return "色または表示制御の保持に失敗";
                return null;
            }
            catch (Exception e) { return "コピー検証失敗: " + e.Message; }
            finally { if (copy) Object.DestroyImmediate(copy); }
        }

        private void Scan()
        {
            var log = new System.Text.StringBuilder();
            try
            {
                var mats = root.GetComponentsInChildren<Renderer>(true)
                    .SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray();
                var clips = NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a => a.runtimeAnimatorController).SelectMany(a => a.runtimeAnimatorController.animationClips))
                    .Where(c => c).Distinct().ToArray();
                int unused = 0, normal = 0, blocked = 0, other = 0;
                log.AppendLine("NN Optimizer audit / alpha.108 / read-only");
                log.AppendLine("Materials: " + mats.Length + " / AnimationClips: " + clips.Length);
                foreach (var m in mats.OrderBy(m => m.name))
                {
                    if (!NNOptimizerPlanner.SupportsSource(m))
                    { other++; continue; }
                    string a = Evaluate(m, clips, true);
                    if (a == null) { unused++; log.AppendLine("CANDIDATE 未使用機能除外: " + m.name); continue; }
                    string b = Evaluate(m, clips, false);
                    if (b == null) { normal++; log.AppendLine("CANDIDATE RGBA法線除外: " + m.name + " / 未使用機能保留: " + a); continue; }
                    blocked++;
                    log.AppendLine("KEEP: " + m.name + " / " + a + " / " + b);
                }
                log.AppendLine("Summary: 未使用機能=" + unused + " / 法線のみ=" + normal + " / 保留=" + blocked + " / 対象外=" + other);
                log.AppendLine("元データ変更なし。自動置換なし。描画・VRChat実機は未検証。");
            }
            catch (Exception e) { log.AppendLine("検査中断: " + e.Message); }
            report = log.ToString();
            Debug.Log(report);
        }

        private bool CanEditRoot()
        {
            return root && !EditorApplication.isPlayingOrWillChangePlaymode &&
                !EditorUtility.IsPersistent(root) && root.scene.IsValid() && root.scene.isLoaded &&
                UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(root) == null;
        }

        private AnimationClip[] CurrentClips()
        {
            return NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                .Where(a => a.runtimeAnimatorController).SelectMany(a => a.runtimeAnimatorController.animationClips))
                .Where(c => c).Distinct().ToArray();
        }

        private Material[] CurrentMaterials()
        {
            return root.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m).Distinct().ToArray();
        }

        private static bool PreservesKeyValues(Material source, Material copy)
        {
            if (!source || !copy || !source.HasProperty("_Color") || !copy.HasProperty("_Color") ||
                source.GetColor("_Color") != copy.GetColor("_Color")) return false;
            string[] props = { "_NNVisibilityEnabled", "_NNVisibilityNormal", "_NNVisibilityMirrorVR",
                "_NNVisibilityMirrorDesktop", "_NNVisibilityCameraVR", "_NNVisibilityCameraDesktop", "_NNVisibilityScreenshot" };
            return props.All(p => !source.HasProperty(p) || (copy.HasProperty(p) && source.GetFloat(p) == copy.GetFloat(p)));
        }

        private void Generate()
        {
            if (!CanEditRoot() || !acknowledged) return;
            batch.Clear();
            generatedFor = root;
            var log = new System.Text.StringBuilder("NN Optimizer batch / alpha.108 / generate only\n");
            try
            {
                var clips = CurrentClips();
                var candidates = new List<KeyValuePair<Material, bool>>();
                foreach (var m in CurrentMaterials().OrderBy(m => m.name))
                {
                    if (!NNOptimizerPlanner.SupportsSource(m)) continue;
                    if(root.GetComponentsInChildren<Renderer>(true).Any(r=>r.HasPropertyBlock()&&r.sharedMaterials.Contains(m)))
                    {log.AppendLine("KEEP (PropertyBlock): "+m.name);continue;}
                    if (!EditorUtility.IsPersistent(m) || EditorUtility.IsDirty(m))
                    { log.AppendLine("KEEP (元マテリアル未保存): " + m.name); continue; }
                    if (Evaluate(m, clips, true) == null) candidates.Add(new KeyValuePair<Material, bool>(m, true));
                    else if (Evaluate(m, clips, false) == null) candidates.Add(new KeyValuePair<Material, bool>(m, false));
                    else log.AppendLine("KEEP (検査不合格): " + m.name);
                }
                if (candidates.Count > 0)
                {
                    if (!AssetDatabase.IsValidFolder(BatchRoot) &&
                        string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", "NN_OptimizerBatch")))
                        throw new InvalidOperationException("出力フォルダ作成失敗");
                    string guid = AssetDatabase.CreateFolder(BatchRoot, "Batch_" + Guid.NewGuid().ToString("N"));
                    if (string.IsNullOrEmpty(guid)) throw new InvalidOperationException("バッチフォルダ作成失敗");
                    string folder = AssetDatabase.GUIDToAssetPath(guid);
                    for (int i = 0; i < candidates.Count; i++)
                    {
                        var c = candidates[i];
                        try
                        {
                            string safe = string.Concat(c.Key.name.Select(ch => char.IsLetterOrDigit(ch) || ch == '_' || ch == '-' ? ch : '_'));
                            if (safe.Length > 60) safe = safe.Substring(0, 60);
                            var info = NNOptimizerPlanner.SaveStaticCopy(c.Key, folder + "/" + i.ToString("D3") + "_" + safe + "_NNOpt.mat", c.Value);
                            if (!info.IsCurrent() || !PreservesKeyValues(info.source, info.generated))
                            {
                                string matPath = AssetDatabase.GetAssetPath(info.generated);
                                string infoPath = AssetDatabase.GetAssetPath(info);
                                AssetDatabase.DeleteAsset(infoPath);
                                AssetDatabase.DeleteAsset(matPath);
                                throw new InvalidOperationException("生成後の保持検査に失敗");
                            }
                            batch.Add(info);
                            log.AppendLine("GENERATED: " + c.Key.name + " -> " + info.generated.name + " / Color + Visibility PASS");
                        }
                        catch (Exception e) { log.AppendLine("KEEP: " + c.Key.name + " / " + e.Message); }
                    }
                    log.AppendLine("Folder: " + folder);
                }
                log.AppendLine("Generated: " + batch.Count + " / Candidates: " + candidates.Count);
                log.AppendLine("Renderer未変更。元マテリアル未変更。");
            }
            catch (Exception e) { log.AppendLine("検査中断: " + e.Message); }
            report = log.ToString(); Debug.Log(report);
        }

        private void Apply()
        {
            if (!CanEditRoot() || !acknowledged || generatedFor != root || batch.Count == 0) return;
            var log = new System.Text.StringBuilder("NN Optimizer batch / alpha.108 / apply\n");
            try
            {
                var clips = CurrentClips();
                var map = new Dictionary<Material, Material>();
                var blockedMaterials=new HashSet<Material>(root.GetComponentsInChildren<Renderer>(true).Where(r=>r.HasPropertyBlock()).SelectMany(r=>r.sharedMaterials));
                foreach (var info in batch)
                {
                    if (!info || !info.IsCurrent() || blockedMaterials.Contains(info.source) || EditorUtility.IsDirty(info.generated) ||
                        !PreservesKeyValues(info.source, info.generated) || Evaluate(info.source, clips, info.unusedProfile) != null)
                    { log.AppendLine("KEEP: 生成後に状態変化・検査不合格"); continue; }
                    // Detect manual changes in the generated copy, not just color/visibility.
                    Material expected = null;
                    try
                    {
                        expected = NNOptimizerPlanner.BuildCopy(info.source, info.unusedProfile);
                        if (!SameMaterialValues(expected, info.generated))
                        { log.AppendLine("KEEP (生成コピー変更): " + info.source.name); continue; }
                        map[info.source] = info.generated;
                    }
                    finally { if (expected) Object.DestroyImmediate(expected); }
                }
                int slots = Replace(map, true);
                log.AppendLine("Applied slots: " + slots + " / validated materials: " + map.Count);
                log.AppendLine("元マテリアル未変更。Undoまたは復元ボタンで戻せます。");
            }
            catch (Exception e) { log.AppendLine("適用中断: " + e.Message); }
            report = log.ToString(); Debug.Log(report);
        }

        internal static bool SameMaterialValues(Material a, Material b)
        {
            if (!a || !b || a.shader != b.shader || a.renderQueue != b.renderQueue ||
                a.enableInstancing != b.enableInstancing || a.doubleSidedGI != b.doubleSidedGI ||
                a.globalIlluminationFlags != b.globalIlluminationFlags ||
                !new HashSet<string>(a.shaderKeywords).SetEquals(b.shaderKeywords)) return false;
            if(a.GetTag("RenderType",false)!=b.GetTag("RenderType",false))return false;
            foreach (string pass in Enumerable.Range(0,a.passCount).Select(a.GetPassName).Where(p=>!string.IsNullOrEmpty(p)).Distinct())
                if (b.FindPass(pass)<0 || a.GetShaderPassEnabled(pass) != b.GetShaderPassEnabled(pass)) return false;
            var shader = a.shader;
            for (int i = 0; i < shader.GetPropertyCount(); i++)
            {
                string p = shader.GetPropertyName(i);
                switch (shader.GetPropertyType(i))
                {
                    case ShaderPropertyType.Color: if (a.GetColor(p) != b.GetColor(p)) return false; break;
                    case ShaderPropertyType.Vector: if (a.GetVector(p) != b.GetVector(p)) return false; break;
                    case ShaderPropertyType.Texture:
                        if (a.GetTexture(p) != b.GetTexture(p) || a.GetTextureScale(p) != b.GetTextureScale(p) ||
                            a.GetTextureOffset(p) != b.GetTextureOffset(p)) return false;
                        break;
                    case ShaderPropertyType.Int: if (a.GetInteger(p) != b.GetInteger(p)) return false; break;
                    case ShaderPropertyType.Float:
                    case ShaderPropertyType.Range: if (a.GetFloat(p) != b.GetFloat(p)) return false; break;
                    default: return false;
                }
            }
            return true;
        }

        private void RoundTrip()
        {
            if(!CanEditRoot())return;
            var copies=new Dictionary<Material,Material>();var log=new System.Text.StringBuilder("NN OPTIMIZER ROUNDTRIP / alpha.108 / temporary preview\n");
            UnityEngine.SceneManagement.Scene scene=default;
            try
            {
                var clips=CurrentClips();int held=0,passed=0,slots=0;
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                foreach(var m in CurrentMaterials().Where(NNOptimizerPlanner.SupportsSource))
                {
                    if(renderers.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock()))
                    {held++;log.AppendLine("HOLD / "+m.name+" / property block");continue;}
                    bool profile=Evaluate(m,clips,true)==null;
                    if(!profile&&Evaluate(m,clips,false)!=null){held++;log.AppendLine("HOLD / "+m.name+" / eligibility");continue;}
                    var copy=NNOptimizerPlanner.BuildCopy(m,profile);copies.Add(m,copy);
                    Material expected=null;
                    try
                    {
                        expected=NNOptimizerPlanner.BuildCopy(m,profile);
                        if(!SameMaterialValues(expected,copy)||!PreservesKeyValues(m,copy))
                            throw new InvalidOperationException("copy mismatch "+m.name);
                    }
                    finally{if(expected)Object.DestroyImmediate(expected);}
                }
                scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
                var reverse=copies.ToDictionary(k=>k.Value,k=>k.Key);
                foreach(var r in renderers)
                {
                    var original=r.sharedMaterials;
                    if(!original.Any(m=>m&&copies.ContainsKey(m)))continue;
                    var go=new GameObject("NN Temporary Slots");
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                    var preview=go.AddComponent<MeshRenderer>();
                    preview.sharedMaterials=original;
                    var a=preview.sharedMaterials;
                    int count=MapSlots(a,copies);
                    preview.sharedMaterials=a;
                    var applied=preview.sharedMaterials;
                    bool applyOK=applied.Length==original.Length && applied.SequenceEqual(original.Select(m=>m&&copies.TryGetValue(m,out var v)?v:m));
                    int restored=MapSlots(applied,reverse);
                    preview.sharedMaterials=applied;
                    bool ok=applyOK&&count==restored&&preview.sharedMaterials.SequenceEqual(original)&&r.sharedMaterials.SequenceEqual(original);
                    if(!ok)throw new InvalidOperationException("slot roundtrip mismatch "+r.name);
                    slots+=count;passed++;
                }
                log.AppendLine("NN OPTIMIZER ROUNDTRIP "+(copies.Count>0&&passed>0&&held==0?"PASS":"HOLD")+" / materials="+copies.Count+" / held="+held+" / renderers="+passed+" / slots="+slots+" / clips="+clips.Length+" / temporary only / persistent save and real apply not tested");
            }
            catch(Exception e){log.AppendLine("NN OPTIMIZER ROUNDTRIP HOLD / "+e);}
            finally
            {
                if(scene.IsValid())UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);
                foreach(var m in copies.Values)if(m)Object.DestroyImmediate(m);
            }
            report=log.ToString();Debug.Log(report);
        }

        internal static int MapSlots(Material[] materials,Dictionary<Material,Material> map)
        {
            int count=0;
            for(int i=0;i<materials.Length;i++)
                if(materials[i]&&map.TryGetValue(materials[i],out var next)&&next&&next!=materials[i])
                {materials[i]=next;count++;}
            return count;
        }

        private void Restore()
        {
            if (!CanEditRoot()) return;
            var log = new System.Text.StringBuilder("NN Optimizer batch / alpha.108 / restore\n");
            try
            {
                var map = new Dictionary<Material, Material>();
                if (AssetDatabase.IsValidFolder(BatchRoot))
                {
                    var infos = AssetDatabase.FindAssets("t:NNOptimizerStaticAsset", new[] { BatchRoot })
                        .Select(g => AssetDatabase.LoadAssetAtPath<NNOptimizerStaticAsset>(AssetDatabase.GUIDToAssetPath(g)))
                        .Where(a => a && a.source && a.generated).GroupBy(a => a.generated);
                    foreach (var group in infos)
                    {
                        var sources = group.Select(a => a.source).Distinct().ToArray();
                        if (sources.Length == 1) map[group.Key] = sources[0];
                        else log.AppendLine("KEEP (復元先が重複): " + group.Key.name);
                    }
                }
                log.AppendLine("Restored slots: " + Replace(map, false));
                log.AppendLine("生成アセットは削除していません。");
            }
            catch (Exception e) { log.AppendLine("復元中断: " + e.Message); }
            report = log.ToString(); Debug.Log(report);
        }

        private int Replace(Dictionary<Material, Material> map, bool apply)
        {
            if (!CanEditRoot()) return 0;
            var changes = new List<KeyValuePair<Renderer, Material[]>>();
            int slots = 0;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (apply && renderer.HasPropertyBlock()) continue;
                var materials = renderer.sharedMaterials;
                int changed=MapSlots(materials,map);
                slots+=changed;
                if (changed>0) changes.Add(new KeyValuePair<Renderer, Material[]>(renderer, materials));
            }
            if (changes.Count == 0) return 0;
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            string title = apply ? "NN Optimizer Apply" : "NN Optimizer Restore";
            Undo.SetCurrentGroupName(title);
            try
            {
                foreach (var change in changes)
                {
                    Undo.RecordObject(change.Key, title);
                    change.Key.sharedMaterials = change.Value;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(change.Key);
                    EditorUtility.SetDirty(change.Key);
                }
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(root.scene);
                Undo.CollapseUndoOperations(group);
                return slots;
            }
            catch { Undo.RevertAllDownToGroup(group); throw; }
        }
    }

    internal sealed class NNOptimizerWindow : EditorWindow
    {
        private Material source,scannedSource;
        private List<string> risks,packingRisks;
        private bool acknowledged,unusedProfile;
        private Vector2 scroll;
        [MenuItem("ねこねこツール/NN - Toon Shader/Shader Optimizer (試験版)")]
        internal static void Open()
        {
            var w=GetWindow<NNOptimizerWindow>("NN Shader Optimizer");
            w.source=Selection.activeObject as Material;w.risks=null;w.packingRisks=null;w.acknowledged=false;w.unusedProfile=false;
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("通常・アウトライン・対応透明描画の静的最適化コピーを生成します。元マテリアル・Renderer・アニメーションは変更しません。",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            source=(Material)EditorGUILayout.ObjectField("元マテリアル",source,typeof(Material),false);
            if(EditorGUI.EndChangeCheck()){risks=null;packingRisks=null;acknowledged=false;}
            if(!source)return;
            for(int mode=0;mode<4;mode++)
            {
                string reason=NNGlobalMaskArrayBuilder.Validate(source,mode>0,mode==2,mode==3);
                EditorGUILayout.LabelField(new[]{"Global Mask","Global Mask + RGBAカラー","3配列","2配列 + RGBA法線除外"}[mode],reason??"形式適合");
            }
            EditorGUILayout.HelpBox("配列化では画像差し替えや関連プロパティ曲線も保守的に検査します。検出時はこの画面からの生成を保留します。",MessageType.Info);
            if(packingRisks!=null)EditorGUILayout.LabelField("配列化関連候補 "+packingRisks.Count+" 件");
            using(new EditorGUI.DisabledScope(packingRisks==null||packingRisks.Count!=0||scannedSource!=source))
            if(GUILayout.Button("配列方式を選択・生成"))
            {
                try
                {
                    packingRisks=NNOptimizerPlanner.ClipRisks(source,NNOptimizerPlanner.ProjectClips(),true);
                    if(packingRisks.Count==0)NNGlobalMaskArrayWindow.OpenFor(source);
                    else EditorUtility.DisplayDialog("配列化保留","関連アニメーションを検出しました。","OK");
                }
                catch(Exception e){packingRisks=null;Debug.LogException(e);}
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("コンパイル時除外",EditorStyles.boldLabel);
            if(NNOptimizerPlanner.SupportsSource(source)&&source.shader.name!=NNGlobalMaskArrayBuilder.OriginalShader)unusedProfile=true;
            EditorGUI.BeginChangeCheck();
            using(new EditorGUI.DisabledScope(source.shader && source.shader.name!=NNGlobalMaskArrayBuilder.OriginalShader))
                unusedProfile=EditorGUILayout.ToggleLeft("未使用機能除外プロファイル（描画方式に応じて自動判定）",unusedProfile);
            if(EditorGUI.EndChangeCheck()){risks=null;acknowledged=false;}
            string error=NNOptimizerPlanner.StaticStateError(source,unusedProfile);
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
            if(GUILayout.Button("プロジェクトのAnimationClipを事前検査"))
            {
                try{var clips=NNOptimizerPlanner.ProjectClips();risks=NNOptimizerPlanner.ClipRisks(source,clips,false,unusedProfile);packingRisks=NNOptimizerPlanner.ClipRisks(source,clips,true);scannedSource=source;acknowledged=false;}
                catch(Exception e){risks=null;packingRisks=null;Debug.LogException(e);}
            }
            if(risks!=null)
            {
                EditorGUILayout.LabelField("関連候補 "+risks.Count+" 件");
                scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.MaxHeight(120));
                foreach(string line in risks.Concat(packingRisks??new List<string>()).Distinct())EditorGUILayout.LabelField(line,EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.HelpBox("検査は保存済みAnimationClipが対象。動的生成、外部スクリプト、MaterialPropertyBlock、ビルド時の追加処理は検出保証外。除外後はRGBA法線をONにしても反映されません。",MessageType.Warning);
            acknowledged=EditorGUILayout.ToggleLeft("静的用途を確認し、別コピーのみ生成する",acknowledged);
            using(new EditorGUI.DisabledScope(error!=null||risks==null||risks.Count!=0||scannedSource!=source||!acknowledged))
            if(GUILayout.Button(unusedProfile?"未使用機能除外コピーを生成":"RGBA法線除外コピーを生成"))
            {
                string p=EditorUtility.SaveFilePanelInProject("最適化コピー",source.name+"_NNOpt","mat","別コピーとして保存");
                if(!string.IsNullOrEmpty(p))
                    try{var info=NNOptimizerPlanner.SaveStaticCopy(source,p,unusedProfile);Selection.activeObject=info.generated;EditorGUIUtility.PingObject(info.generated);}
                    catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("生成不可",e.Message,"OK");}
            }
        }
    }

    public sealed class NNOptimizerStaticInspector : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor,MaterialProperty[] properties)
        {
            EditorGUILayout.HelpBox("未使用機能をコンパイル時に除外した静的試験コピー。編集は元マテリアルで行い再生成してください。自動適用・VRChat動作は未検証です。",MessageType.Info);
            if(editor.targets.Length!=1 || !(editor.target is Material m))return;
            var matches=AssetDatabase.FindAssets("t:NNOptimizerStaticAsset",new[]{"Assets"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<NNOptimizerStaticAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a=>a && a.generated==m).Take(2).ToArray();
            if(matches.Length!=1){EditorGUILayout.HelpBox("管理情報なし・重複",MessageType.Warning);return;}
            var info=matches[0];
            EditorGUILayout.LabelField(info.unusedProfile?"除外：未使用機能プロファイル（描画方式別）":"除外：RGBA法線");
            EditorGUILayout.LabelField("最適化方式",info.generated.shader.name);
            EditorGUILayout.LabelField(info.IsCurrent()?"元データ一致（アニメーションは別途再検査）":"元データ変更・再生成が必要");
            if(info.source && GUILayout.Button("元マテリアルを選択（復元用）"))
            {Selection.activeObject=info.source;EditorGUIUtility.PingObject(info.source);}
        }
    }
}
#endif
