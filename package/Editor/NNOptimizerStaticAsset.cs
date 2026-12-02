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
        public bool IsCurrent()
        {
            if(!source || !generated || !generated.shader || generated.shader.name!=NNOptimizerPlanner.StaticShader ||
                EditorUtility.IsDirty(source) || buildTarget!=EditorUserBuildSettings.activeBuildTarget.ToString())return false;
            string p=AssetDatabase.GetAssetPath(source);
            return !string.IsNullOrEmpty(p) && NNOptimizerPlanner.StaticStateError(source)==null &&
                AssetDatabase.GetAssetDependencyHash(p).ToString()==sourceHash;
        }
    }

    internal static class NNOptimizerPlanner
    {
        internal const string StaticShader="Hidden/NNToonOptimizerNoRGBANormal";
        internal static string StaticStateError(Material m)
        {
            if(!m || !m.shader || m.shader.name!=NNGlobalMaskArrayBuilder.OriginalShader)return "通常Opaqueのみ対応";
            if(m.GetTag("RenderType",false)!="Opaque")return "Opaque以外は対象外";
            var s=Shader.Find(StaticShader);
            if(!s || !s.isSupported)return "最適化シェーダー非対応";
            if(!m.HasProperty("_NNPoiRGBANormalEnabled") || m.GetFloat("_NNPoiRGBANormalEnabled")!=0f)
                return "RGBA法線が明示的にOFFではありません";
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
        internal static List<string> ClipRisks(Material source,IEnumerable<AnimationClip> clips)
        {
            var risks=new List<string>();
            foreach(var clip in clips)
            {
                if(!clip)continue;
                foreach(var b in AnimationUtility.GetCurveBindings(clip))
                    if(RelevantBinding(b))risks.Add(clip.name+" / "+b.path+" / "+b.propertyName);
                foreach(var b in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                {
                    if(RelevantBinding(b))risks.Add(clip.name+" / "+b.path+" / "+b.propertyName);
                    foreach(var k in AnimationUtility.GetObjectReferenceCurve(clip,b))
                        if(k.value==source)risks.Add(clip.name+" / 元マテリアルへの差し替え");
                }
            }
            return risks.Distinct().ToList();
        }
        internal static AnimationClip[] ProjectClips()
        {
            return AssetDatabase.FindAssets("t:AnimationClip").Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .SelectMany(p=>AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()).Distinct().ToArray();
        }
        internal static bool CanStrip(Material source,IEnumerable<AnimationClip> clips)
        {
            return StaticStateError(source)==null && ClipRisks(source,clips).Count==0;
        }

        internal static NNOptimizerStaticAsset SaveStaticCopy(Material source,string path)
        {
            string error=StaticStateError(source);
            if(error!=null)throw new InvalidOperationException(error);
            if(ClipRisks(source,ProjectClips()).Count!=0)throw new InvalidOperationException("関連アニメーションを検出しました。除外できません。");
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
                copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Shader.Find(StaticShader));
                info=ScriptableObject.CreateInstance<NNOptimizerStaticAsset>();
                info.source=source;info.generated=copy;info.sourceHash=AssetDatabase.GetAssetDependencyHash(sourcePath).ToString();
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

    internal sealed class NNOptimizerWindow : EditorWindow
    {
        private Material source,scannedSource;
        private List<string> risks;
        private bool acknowledged;
        private Vector2 scroll;
        [MenuItem("ねこねこツール/NN - Toon Shader/Shader Optimizer (試験版)")]
        internal static void Open()
        {
            var w=GetWindow<NNOptimizerWindow>("NN Shader Optimizer");
            w.source=Selection.activeObject as Material;w.risks=null;w.acknowledged=false;
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("通常Opaqueの最適化コピーを生成します。元マテリアル・Renderer・アニメーションは変更しません。",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            source=(Material)EditorGUILayout.ObjectField("元マテリアル",source,typeof(Material),false);
            if(EditorGUI.EndChangeCheck()){risks=null;acknowledged=false;}
            if(!source)return;
            for(int mode=0;mode<3;mode++)
            {
                string reason=NNGlobalMaskArrayBuilder.Validate(source,mode>0,mode>1);
                EditorGUILayout.LabelField(new[]{"Global Mask","Global Mask + RGBAカラー","3配列"}[mode],reason??"形式適合");
            }
            if(GUILayout.Button("配列方式を選択・生成"))NNGlobalMaskArrayWindow.OpenFor(source);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("コンパイル時除外：RGBA法線のみ",EditorStyles.boldLabel);
            string error=NNOptimizerPlanner.StaticStateError(source);
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
            if(GUILayout.Button("プロジェクトのAnimationClipを事前検査"))
            {
                try{risks=NNOptimizerPlanner.ClipRisks(source,NNOptimizerPlanner.ProjectClips());scannedSource=source;acknowledged=false;}
                catch(Exception e){risks=null;Debug.LogException(e);}
            }
            if(risks!=null)
            {
                EditorGUILayout.LabelField("関連候補 "+risks.Count+" 件");
                scroll=EditorGUILayout.BeginScrollView(scroll,GUILayout.MaxHeight(120));
                foreach(string line in risks)EditorGUILayout.LabelField(line,EditorStyles.wordWrappedLabel);
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.HelpBox("検査は保存済みAnimationClipが対象。動的生成、外部スクリプト、MaterialPropertyBlock、ビルド時の追加処理は検出保証外。除外後はRGBA法線をONにしても反映されません。",MessageType.Warning);
            acknowledged=EditorGUILayout.ToggleLeft("静的用途を確認し、別コピーのみ生成する",acknowledged);
            using(new EditorGUI.DisabledScope(error!=null||risks==null||risks.Count!=0||scannedSource!=source||!acknowledged))
            if(GUILayout.Button("RGBA法線除外コピーを生成"))
            {
                string p=EditorUtility.SaveFilePanelInProject("最適化コピー",source.name+"_NNOpt","mat","別コピーとして保存");
                if(!string.IsNullOrEmpty(p))
                    try{var info=NNOptimizerPlanner.SaveStaticCopy(source,p);Selection.activeObject=info.generated;EditorGUIUtility.PingObject(info.generated);}
                    catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("生成不可",e.Message,"OK");}
            }
        }
    }

    public sealed class NNOptimizerStaticInspector : ShaderGUI
    {
        public override void OnGUI(MaterialEditor editor,MaterialProperty[] properties)
        {
            EditorGUILayout.HelpBox("RGBA法線をコンパイル時に除外した静的試験コピー。編集は元マテリアルで行い再生成してください。自動適用・VRChat動作は未検証です。",MessageType.Info);
            if(editor.targets.Length!=1 || !(editor.target is Material m))return;
            var matches=AssetDatabase.FindAssets("t:NNOptimizerStaticAsset",new[]{"Assets"})
                .Select(g=>AssetDatabase.LoadAssetAtPath<NNOptimizerStaticAsset>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(a=>a && a.generated==m).Take(2).ToArray();
            if(matches.Length!=1){EditorGUILayout.HelpBox("管理情報なし・重複",MessageType.Warning);return;}
            var info=matches[0];
            EditorGUILayout.LabelField(info.IsCurrent()?"元データ一致（アニメーションは別途再検査）":"元データ変更・再生成が必要");
            if(info.source && GUILayout.Button("元マテリアルを選択（復元用）"))
            {Selection.activeObject=info.source;EditorGUIUtility.PingObject(info.source);}
        }
    }
}
#endif
