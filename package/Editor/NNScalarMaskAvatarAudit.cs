#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    internal static class NNScalarMaskAvatarAudit
    {
        static readonly string[] Names=NNScalarMaskPackingCandidate.Properties;
        const string Menu="ねこねこツール/NN - Toon Shader/開発専用/マスク統合 アバター適合性調査";
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/テクスチャ統合候補調査")]
        static void Inventory()
        {
            var root=Selection.activeGameObject;
            if(!root){Debug.LogWarning("NN TEXTURE INVENTORY HOLD / select avatar root");return;}
            var mats=root.GetComponentsInChildren<Renderer>(true).SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.shader).Distinct().ToArray();
            foreach(var m in mats)
            {
                var props=Enumerable.Range(0,m.shader.GetPropertyCount()).Where(i=>m.shader.GetPropertyType(i)==ShaderPropertyType.Texture)
                    .Select(i=>m.shader.GetPropertyName(i)).ToArray();
                var assigned=props.Where(p=>m.GetTexture(p)).ToArray();
                var maskProps=props.Where(p=>p.IndexOf("mask",StringComparison.OrdinalIgnoreCase)>=0).ToArray();
                Debug.Log("NN TEXTURE INVENTORY / "+m.name+" / shader="+m.shader.name+" / assigned="+assigned.Length+"/"+props.Length+
                    " / mask properties="+maskProps.Length+" / assigned masks="+string.Join(", ",maskProps.Where(p=>m.GetTexture(p)))+
                    " / unassigned masks="+string.Join(", ",maskProps.Where(p=>!m.GetTexture(p))),m);
                foreach(string p in assigned)
                {
                    var t=m.GetTexture(p);
                    if(t is Texture2D t2)Debug.Log("NN TEXTURE DETAIL / "+m.name+" / "+p+" / "+t2.name+" / "+t2.width+"x"+t2.height+" / "+t2.graphicsFormat+
                        " / mips="+t2.mipmapCount+" / readable="+t2.isReadable+" / filter="+t2.filterMode+" / wrap="+t2.wrapModeU+","+t2.wrapModeV+
                        " / ST="+m.GetTextureScale(p)+","+m.GetTextureOffset(p),m);
                    else Debug.Log("NN TEXTURE DETAIL / "+m.name+" / "+p+" / "+t.dimension,m);
                }
            }
            Debug.Log("NN TEXTURE INVENTORY COMPLETE / materials="+mats.Length+" / READ ONLY / assigned properties are not compiled bindings");
        }

        [MenuItem(Menu)]
        static void Audit()
        {
            var root=Selection.activeGameObject;
            if(!root){Debug.LogWarning("SCALAR MASK AVATAR HOLD / select avatar root in Hierarchy");return;}
            try
            {
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
                // Conservatively include controllers and all project clips (including VRC layers not exposed by Animator).
                var clips=AssetDatabase.FindAssets("t:AnimationClip").SelectMany(g=>AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)).OfType<AnimationClip>())
                    .Concat(root.GetComponentsInChildren<Animator>(true).Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(x=>x).Distinct().ToArray();
                var risks=new HashSet<string>();
                foreach(var clip in clips)
                {
                    foreach(var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                        if(typeof(Renderer).IsAssignableFrom(binding.type) && (binding.propertyName.IndexOf("material",StringComparison.OrdinalIgnoreCase)>=0 || Names.Any(n=>binding.propertyName.Contains(n))))
                            risks.Add(clip.name+" / "+binding.path+" / "+binding.propertyName);
                    foreach(var binding in AnimationUtility.GetCurveBindings(clip))
                        if(Names.Any(n=>binding.propertyName.Contains(n)))risks.Add(clip.name+" / "+binding.path+" / "+binding.propertyName);
                }
                int eligible=0,hold=0,skip=0;
                foreach(var mat in mats)
                {
                    if(!mat.shader || mat.shader.name!=NNGlobalMaskArrayBuilder.OriginalShader){skip++;Debug.Log("SCALAR MASK OTHER / "+mat.name+" / shader="+(mat.shader?mat.shader.name:"missing"),mat);continue;}
                    var reasons=new List<string>();
                    if(mat.GetTag("RenderType",false)!="Opaque"||mat.renderQueue>(int)RenderQueue.GeometryLast)reasons.Add("not opaque");
                    if(renderers.Any(r=>r.sharedMaterials.Contains(mat)&&r.HasPropertyBlock()))reasons.Add("renderer property block");
                    var target=Shader.Find(NNScalarMaskPackingCandidate.CandidateShader);
                    if(!target||!target.isSupported)reasons.Add("candidate unsupported");
                    else foreach(string k in mat.shaderKeywords)if(!target.keywordSpace.FindKeyword(k).isValid)reasons.Add("keyword "+k);
                    if(QualitySettings.globalTextureMipmapLimit!=0)reasons.Add("global mip limit nonzero");
                    Texture2D first=null;int assigned=0;
                    foreach(string p in Names)
                    {
                        if(!mat.HasProperty(p)){reasons.Add(p+" missing property");continue;}
                        var raw=mat.GetTexture(p);if(!raw)continue;assigned++;
                        if(!(raw is Texture2D t)){reasons.Add(p+" not Texture2D");continue;}
                        if(!t.isReadable||t.format!=TextureFormat.RGBA32||t.graphicsFormat!=GraphicsFormat.R8G8B8A8_UNorm)reasons.Add(p+" requires readable linear RGBA32 (no automatic import changes)");
                        var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                        if(importer&&importer.streamingMipmaps)reasons.Add(p+" streaming mipmaps");
                        if(first&&(t.width!=first.width||t.height!=first.height||t.mipmapCount!=first.mipmapCount||t.filterMode!=first.filterMode||
                            t.wrapModeU!=first.wrapModeU||t.wrapModeV!=first.wrapModeV||t.anisoLevel!=first.anisoLevel||t.mipMapBias!=first.mipMapBias))reasons.Add(p+" resolution/mips/sampling mismatch");
                        if(!first)first=t;
                    }
                    if(assigned<2)reasons.Add("fewer than two assigned masks; no proven texture memory benefit");
                    if(assigned==0)Debug.Log("SCALAR MASK UNUSED PROFILE RESEARCH / "+mat.name+" / all four masks unassigned / possible constant-white specialization; animation and other shader passes not validated",mat);
                    if(risks.Count>0)reasons.Add("project-wide possible material/texture animation; requires manual scope review");
                    bool ok=reasons.Count==0;
                    if(ok)eligible++;else hold++;
                    Debug.Log("SCALAR MASK MATERIAL "+(ok?"CANDIDATE":"HOLD")+" / "+mat.name+" / assigned masks="+assigned+"/4 / "+(ok?"static checks only; avatar parity pending":string.Join(" | ",reasons)),mat);
                }
                foreach(string risk in risks.OrderBy(x=>x).Take(30))Debug.Log("SCALAR MASK ANIMATION RISK / "+risk);
                Debug.Log("SCALAR MASK AVATAR AUDIT / root="+root.name+" / renderers="+renderers.Length+" / unique materials="+mats.Length+" / candidate="+eligible+" / hold="+hold+" / other shaders="+skip+" / scanned clips="+clips.Length+" / possible animation bindings="+risks.Count+" / READ ONLY / no conversion");
            }
            catch(Exception e){Debug.LogError("SCALAR MASK AVATAR HOLD / "+e);}
        }
    }
}
#endif
