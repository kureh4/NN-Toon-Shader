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
