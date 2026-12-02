#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    internal static class NNCombinedOptimizerAssetTests
    {
        [MenuItem("ねこねこツール/NN - Toon Shader/表示制御テスト用マテリアル作成")]
        private static void CreateVisibilityMaterials()
        {
            var shader = Shader.Find("NN/NNToon Shader");
            if (!shader || !shader.isSupported)
            {
                EditorUtility.DisplayDialog("NN - Toon Shader", "通常シェーダーが見つからないか、使用できません。", "OK");
                return;
            }
            string[] props = { "_NNVisibilityEnabled", "_NNVisibilityNormal", "_NNVisibilityMirrorVR",
                "_NNVisibilityMirrorDesktop", "_NNVisibilityCameraVR", "_NNVisibilityCameraDesktop", "_NNVisibilityScreenshot" };
            var probe = new Material(shader);
            try
            {
                if (props.Any(p => !probe.HasProperty(p)) || !probe.HasProperty("_Color"))
                {
                    EditorUtility.DisplayDialog("NN - Toon Shader", "必要なシェーダープロパティが不足しています。", "OK");
                    return;
                }
            }
            finally { Object.DestroyImmediate(probe); }

            const string root = "Assets/NN_VisibilityTest";
            if (!AssetDatabase.IsValidFolder(root))
            {
                if (string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets", "NN_VisibilityTest")))
                {
                    Debug.LogError("NN Visibility: テストフォルダ作成失敗");
                    return;
                }
            }
            string folderPath = AssetDatabase.GenerateUniqueAssetPath(root + "/Materials");
            string guid = AssetDatabase.CreateFolder(root, System.IO.Path.GetFileName(folderPath));
            if (string.IsNullOrEmpty(guid))
            {
                Debug.LogError("NN Visibility: テストフォルダ作成失敗");
                return;
            }
            string folder = AssetDatabase.GUIDToAssetPath(guid);
            var created = new System.Collections.Generic.List<Object>();
            try
            {
                void Make(string name, Color color, float[] values)
                {
                    var mat = new Material(shader);
                    try
                    {
                        mat.SetColor("_Color", color);
                        for (int i = 0; i < props.Length; i++) mat.SetFloat(props[i], values[i]);
                        AssetDatabase.CreateAsset(mat, folder + "/" + name + ".mat");
                        AssetDatabase.SaveAssetIfDirty(mat);
                        created.Add(mat);
                    }
                    finally { if (mat && !EditorUtility.IsPersistent(mat)) Object.DestroyImmediate(mat); }
                }
                Make("01_Control_AllVisible", new Color(0.2f, 1f, 0.3f, 1f), new float[] {0,1,1,1,1,1,1});
                Make("02_HideInMirror", new Color(1f, 0.3f, 0.55f, 1f), new float[] {1,1,0,0,1,1,1});
                Make("03_HideInCamera", new Color(0.25f, 0.65f, 1f, 1f), new float[] {1,1,1,1,0,0,0});
                Selection.objects = created.ToArray();
                EditorGUIUtility.PingObject(created[1]);
                Debug.Log("NN Visibility: テスト用マテリアル3個作成完了: " + folder);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                Debug.LogWarning("NN Visibility: 作成途中のファイルは " + folder + " に残っています。");
            }
        }

        [MenuItem("ねこねこツール/NN - Toon Shader/表示制御・Optimizer設定保持検証")]
        private static void RunVisibility()
        {
            string[] props={"_NNVisibilityEnabled","_NNVisibilityNormal","_NNVisibilityMirrorVR",
                "_NNVisibilityMirrorDesktop","_NNVisibilityCameraVR","_NNVisibilityCameraDesktop","_NNVisibilityScreenshot"};
            string[] standard={NNGlobalMaskArrayBuilder.OriginalShader,"Hidden/NNToonOutline","Hidden/NNToonCutout",
                "Hidden/NNToonCutoutOutline","Hidden/NNToonTransparent","Hidden/NNToonTransparentOutline"};
            string[] generated={NNGlobalMaskArrayBuilder.ArrayShader,NNGlobalMaskArrayBuilder.CombinedShader,
                NNGlobalMaskArrayBuilder.NormalShader,NNOptimizerPlanner.StaticShader,NNGlobalMaskArrayBuilder.PackedStripShader,NNOptimizerPlanner.UnusedShader};
            const int expected=25;
            int passed=0,total=0;
            Material source=null;
            void Check(string label,bool ok)
            {
                total++;
                if(ok){passed++;Debug.Log("NN Visibility PASS: "+label);}
                else Debug.LogError("NN Visibility FAIL: "+label);
            }
            bool Matches(Material m,float[] values)=>m && props.Select((p,i)=>m.HasProperty(p)&&m.GetFloat(p)==values[i]).All(x=>x);
            try
            {
                foreach(string name in standard.Concat(generated))
                {
                    var sh=Shader.Find(name);Material m=null;
                    try
                    {
                        if(sh)m=new Material(sh);
                        Check(name+" / defaults",sh && sh.isSupported && Matches(m,new float[]{0,1,1,1,1,1,1}));
                    }
                    finally{if(m)Object.DestroyImmediate(m);}
                }
                var original=Shader.Find(standard[0]);
                if(!original)throw new InvalidOperationException("通常NNシェーダーなし");
                source=new Material(original);
                foreach(var values in new[]{new float[]{1,0,1,0,1,0,1},new float[]{0,1,0,1,0,1,0}})
                {
                    for(int i=0;i<props.Length;i++)source.SetFloat(props[i],values[i]);
                    foreach(string name in generated)
                    {
                        Material copy=null;
                        try
                        {
                            copy=NNGlobalMaskArrayBuilder.CopyTyped(source,Shader.Find(name));
                            Check(name+" / typed copy, enabled="+values[0],Matches(copy,values));
                        }
                        catch(Exception e){Check(name+" / "+e.Message,false);}
                        finally{if(copy)Object.DestroyImmediate(copy);}
                    }
                }
                Check("source settings unchanged by copy",source.shader==original && Matches(source,new float[]{0,1,0,1,0,1,0}));
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(source)Object.DestroyImmediate(source);
                Debug.Log("NN Visibility self-test: "+passed+" / "+expected+" PASS (executed "+total+"). Property-copy test only; no rendered pixels or VRChat runtime tested.");
            }
        }

        [MenuItem("ねこねこツール/NN - Toon Shader/Optimizer 保存・復元参照検証")]
        private static void Run()
        {
            string folder=null;
            Material source=null;Texture2D tex=null;AnimationClip clip=null;
            int passed=0,total=0;
            const int expected=10;
            bool blockedByProject=false;
            void Check(string label,bool ok)
            {
                total++;
                if(ok){passed++;Debug.Log("NN Opt Asset PASS: "+label);}
                else Debug.LogError("NN Opt Asset FAIL: "+label);
            }
            try
            {
                var shader=Shader.Find(NNGlobalMaskArrayBuilder.OriginalShader);
                if(!shader)throw new InvalidOperationException("通常NNシェーダーなし");
                string name="__NNOptTest_"+Guid.NewGuid().ToString("N");
                folder="Assets/"+name;
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets",name)))throw new InvalidOperationException("検証フォルダ作成失敗");
                source=new Material(shader);
                tex=new Texture2D(4,4,TextureFormat.RGBA32,false,true);
                tex.SetPixels32(Enumerable.Repeat(new Color32(150,90,210,255),16).ToArray());tex.Apply(false,false);
                AssetDatabase.CreateAsset(tex,folder+"/Fixture.asset");AssetDatabase.SaveAssetIfDirty(tex);
                foreach(string p in NNGlobalMaskArrayBuilder.MaskProperties.Concat(NNGlobalMaskArrayBuilder.AlbedoProperties))source.SetTexture(p,tex);
                source.SetFloat("_NNPoiRGBANormalEnabled",0);
                source.SetFloat("_NNPoiRGBAEnabled",1);
                AssetDatabase.CreateAsset(source,folder+"/Source.mat");AssetDatabase.SaveAssetIfDirty(source);
                string hash=AssetDatabase.GetAssetDependencyHash(folder+"/Source.mat").ToString();
                clip=new AnimationClip{name="NN Opt Safety Fixture"};
                AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve("Body",typeof(MeshRenderer),"material._NNPoiRGBANormalEnabled"),AnimationCurve.Constant(0,1,1));
                AssetDatabase.CreateAsset(clip,folder+"/Block.anim");AssetDatabase.SaveAssetIfDirty(clip);
                var fixture=AssetDatabase.LoadAssetAtPath<AnimationClip>(folder+"/Block.anim");
                var projectClips=NNOptimizerPlanner.ProjectClips();
                Check("saved fixture detected by real project scan",fixture && projectClips.Contains(fixture) && NNOptimizerPlanner.ClipRisks(source,new[]{fixture},true).Count>0);
                bool refused=false;
                try{NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Blocked.mat",true,false,true);}
                catch(InvalidOperationException e){refused=e.Message.Contains("AnimationClip");}
                Check("generation rechecks animation and leaves no output",refused && !AssetDatabase.LoadAssetAtPath<Material>(folder+"/Blocked.mat"));
                AssetDatabase.DeleteAsset(folder+"/Block.anim");
                clip=null;
                var risks=NNOptimizerPlanner.ClipRisks(source,NNOptimizerPlanner.ProjectClips(),true);
                if(risks.Count!=0)
                {
                    blockedByProject=true;
                    Debug.LogWarning("NN Opt Asset: プロジェクトの既存関連AnimationClipにより保存検証を保留: "+string.Join("; ",risks.Take(8)));
                    return;
                }
                var info=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Combined.mat",true,false,true);
                Check("combined asset persisted with source and both arrays",info && info.source==source && info.stripsNormal && info.includesAlbedo && !info.includesNormal &&
                    EditorUtility.IsPersistent(info.generatedArray) && EditorUtility.IsPersistent(info.generatedAlbedoArray) &&
                    !info.generatedNormalArray && info.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.PackedStripShader);
                Check("provenance and inspector current",info.IsCurrent() && NNGlobalMaskArrayInspector.CanEdit(info.generatedMaterial,info));
                Check("source unchanged",source.shader==shader && AssetDatabase.GetAssetDependencyHash(folder+"/Source.mat").ToString()==hash);
                var restored=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Combined.mat",true,false,false);
                Check("regeneration without stripping uses a distinct shader and asset",restored && restored.generatedMaterial!=info.generatedMaterial &&
                    restored.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.CombinedShader && !restored.stripsNormal && info.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.PackedStripShader);
                var opt=NNOptimizerPlanner.SaveStaticCopy(source,folder+"/Static.mat");
                Check("static-only copy persisted with restoration reference",opt && opt.source==source && opt.IsCurrent() && EditorUtility.IsPersistent(opt.generated));
                info.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty,null);
                Check("missing packed array rejected",!info.IsCurrent() && !NNGlobalMaskArrayInspector.CanEdit(info.generatedMaterial,info));
                info.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty,info.generatedAlbedoArray);
                Check("restored packed reference accepted",info.IsCurrent());
                source.SetFloat("_NNPoiRGBANormalEnabled",1);EditorUtility.SetDirty(source);
                Check("source normal re-enabled invalidates optimized copies",!info.IsCurrent() && !opt.IsCurrent() && NNGlobalMaskArrayBuilder.Validate(source,true,false,true)!=null);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                foreach(var o in new Object[]{source,tex,clip})if(o && !EditorUtility.IsPersistent(o))Object.DestroyImmediate(o);
                if(!string.IsNullOrEmpty(folder) && AssetDatabase.IsValidFolder(folder) && !AssetDatabase.DeleteAsset(folder))
                    Debug.LogError("NN Opt Asset: 検証フォルダ削除失敗 "+folder);
                Debug.Log("NN Optimizer asset self-test: "+passed+" / "+expected+" PASS (executed "+total+(blockedByProject?"; remaining checks BLOCKED by project clips":"")+")");
            }
        }
    }
}
#endif
