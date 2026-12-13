#if UNITY_EDITOR
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Experimental outline wrapper; do not save, assign or upload the candidate.
    internal static class NNOutlineOptimizerCandidate
    {
        const string Source="Hidden/NNToonOutline", Target="Hidden/NNToonOptimizerOutlineCandidate";
        const string NativePass="Hidden/NNToon_ltspass_opaque", OptimizedPass="Hidden/NNToon_ltspass_opaque_opt_unused";
        static readonly string[] Passes={"FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE","SHADOW_CASTER_OUTLINE","META"};
        static readonly string[] Switches=NNOptimizerPlanner.ProfileSwitches.Concat(new[]{"_NNPoiRGBANormalEnabled"}).Distinct().ToArray();

        static void RequireDX11()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || GraphicsSettings.currentRenderPipeline!=null ||
               SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("Edit Mode / Built-in DX11 required");
        }
        static bool IsOff(Material m,string p)
        {
            int i=m.shader.FindPropertyIndex(p);if(i<0)return false;
            var t=m.shader.GetPropertyType(i);
            return t==ShaderPropertyType.Int?m.GetInteger(p)==0:
                (t==ShaderPropertyType.Float||t==ShaderPropertyType.Range)&&m.GetFloat(p)==0;
        }
        static string CheckStatic(Material m,Shader target)
        {
            if(!m||!m.shader||m.shader.name!=Source||m.GetTag("RenderType",false)!="Opaque")return "outline opaque only";
            if(!target||!target.isSupported)return "candidate shader unsupported";
            var active=Switches.Where(p=>!IsOff(m,p)).ToArray();
            if(active.Length>0)return "enabled or missing switches: "+string.Join(",",active);
            if(m.shaderKeywords.Any(k=>!target.keywordSpace.FindKeyword(k).isValid))return "keyword mismatch";
            if(Passes.Any(p=>m.FindPass(p)<0))return "source pass missing";
            return null;
        }
        static Material Copy(Material m,Shader target)
        {
            string error=CheckStatic(m,target);if(error!=null)throw new InvalidOperationException(error);
            var copy=NNGlobalMaskArrayBuilder.CopyTyped(m,target);
            try
            {
                foreach(string p in Passes)
                {
                    if(copy.FindPass(p)<0)throw new InvalidOperationException("candidate pass missing: "+p);
                    copy.SetShaderPassEnabled(p,m.GetShaderPassEnabled(p));
                }
                for(int i=0;i<m.shader.GetPropertyCount();i++)
                {
                    string p=m.shader.GetPropertyName(i);
                    bool equal;
                    switch(m.shader.GetPropertyType(i))
                    {
                        case ShaderPropertyType.Color: equal=m.GetColor(p)==copy.GetColor(p);break;
                        case ShaderPropertyType.Vector: equal=m.GetVector(p)==copy.GetVector(p);break;
                        case ShaderPropertyType.Int: equal=m.GetInteger(p)==copy.GetInteger(p);break;
                        case ShaderPropertyType.Float:
                        case ShaderPropertyType.Range: equal=m.GetFloat(p)==copy.GetFloat(p);break;
                        case ShaderPropertyType.Texture: equal=m.GetTexture(p)==copy.GetTexture(p)&&m.GetTextureScale(p)==copy.GetTextureScale(p)&&m.GetTextureOffset(p)==copy.GetTextureOffset(p);break;
                        default: equal=false;break;
                    }
                    if(!equal)throw new InvalidOperationException("property mismatch: "+p);
                }
                return copy;
            }
            catch{Object.DestroyImmediate(copy);throw;}
        }
        static ShaderData.VariantCompileInfo Compile(string shaderName,string passName)
        {
            var s=Shader.Find(shaderName);if(!s||!s.isSupported)throw new InvalidOperationException("unsupported "+shaderName);
            var sub=ShaderUtil.GetShaderData(s).GetSubshader(0);
            for(int i=0;i<sub.PassCount;i++)
            {
                var p=sub.GetPass(i);if(p.Name!=passName)continue;
                var info=p.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment,new[]{"DIRECTIONAL"},
                    UnityEditor.Rendering.ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,Graphics.activeTier);
                if(!info.Success||info.ShaderData==null||info.ShaderData.Length==0||info.TextureBindings==null)
                    throw new InvalidOperationException("compile failed "+shaderName+"/"+passName);
                return info;
            }
            throw new InvalidOperationException("missing pass "+passName);
        }
        static float Diff(Color a,Color b)
        {
            return Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        }
        static bool Valid(Color c)
        {
            return new[]{c.r,c.g,c.b,c.a}.All(v=>!float.IsNaN(v)&&!float.IsInfinity(v));
        }

        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/Optimizer アウトライン検証")]
        static void Validate()
        {
            if(!EditorUtility.DisplayDialog("NN Outline","検証用プロジェクトで実行してください。元データは変更しません。","実行","キャンセル"))return;
            Material a=null,b=null,control=null;
            var errors=new List<string>();
            Application.LogCallback callback=(msg,trace,type)=>{if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception||
                msg.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0||msg.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0)errors.Add(msg);};
            Application.logMessageReceived+=callback;
            try
            {
                RequireDX11();
                var source=Shader.Find(Source);var target=Shader.Find(Target);
                if(!source||!target||!source.isSupported||!target.isSupported)throw new InvalidOperationException("wrapper unsupported");
                int bound=0;
                foreach(string pass in Passes.Take(4))
                {
                    var x=Compile(NativePass,pass);var y=Compile(OptimizedPass,pass);
                    var names=new HashSet<string>(x.TextureBindings.Select(t=>t.Name));
                    var after=new HashSet<string>(y.TextureBindings.Select(t=>t.Name));
                    int ac=x.TextureBindings.Select(t=>t.Index).Distinct().Count(),bc=y.TextureBindings.Select(t=>t.Index).Distinct().Count();
                    bool ok=bc<=ac&&after.IsSubsetOf(names)&&((pass=="FORWARD"||pass=="FORWARD_ADD")?bc<ac:true);
                    if(ok)bound++;
                    Debug.Log("NN OUTLINE BINDINGS "+(ok?"PASS":"HOLD")+" / "+pass+" / "+ac+" -> "+bc+
                        " / removed="+string.Join(",",names.Except(after))+" / added="+string.Join(",",after.Except(names)));
                }
                a=new Material(source);
                foreach(string p in Switches)NNScalarMaskPackingCandidate.SetToggle(a,p,0);
                NNScalarMaskPackingCandidate.SetToggle(a,"_UseOutline",1);
                a.SetTexture("_MainTex",Texture2D.whiteTexture);a.SetColor("_Color",new Color(.25f,.45f,.65f,1));
                a.SetTexture("_OutlineTex",Texture2D.whiteTexture);a.SetColor("_OutlineColor",new Color(.85f,.07f,.2f,1));
                a.SetFloat("_OutlineWidth",.12f);
                b=Copy(a,target);control=new Material(a);control.SetFloat("_OutlineWidth",0);
                int passed=0;
                foreach(var rotation in new[]{Quaternion.Euler(35,-35,0),Quaternion.Euler(15,140,0)})
                {
                    Texture2D x=null,y=null,z=null,r=null;
                    try
                    {
                        x=NNCrossShaderPreview.CaptureMaterial(a,rotation);
                        y=NNCrossShaderPreview.CaptureMaterial(b,rotation);
                        z=NNCrossShaderPreview.CaptureMaterial(control,rotation);
                        r=NNCrossShaderPreview.CaptureMaterial(b,rotation);
                        var xp=x.GetPixels();var yp=y.GetPixels();var zp=z.GetPixels();var rp=r.GetPixels();
                        int invalid=0,effect=0,visible=0;float max=0,repeat=0;
                        for(int i=0;i<xp.Length;i++)
                        {
                            if(!Valid(xp[i])||!Valid(yp[i])||!Valid(zp[i])||!Valid(rp[i])){invalid++;continue;}
                            max=Mathf.Max(max,Diff(xp[i],yp[i]));repeat=Mathf.Max(repeat,Diff(yp[i],rp[i]));
                            if(Diff(xp[i],zp[i])>.01f)effect++;
                            if(Diff(xp[i],xp[0])>.02f)visible++;
                        }
                        bool ok=invalid==0&&visible>500&&effect>20&&max<=.001f&&repeat<=.001f&&errors.Count==0;
                        if(ok)passed++;
                        Debug.Log("NN OUTLINE RENDER "+(ok?"PASS":"HOLD")+" / max="+max.ToString("F6")+" / repeat="+repeat.ToString("F6")+
                            " / outline effect pixels="+effect+" / visible="+visible+" / invalid="+invalid+" / errors="+errors.Count);
                    }
                    finally{foreach(var t in new[]{x,y,z,r})if(t)Object.DestroyImmediate(t);}
                }
                Debug.Log("NN OUTLINE FIXTURE "+(bound==4&&passed==2&&errors.Count==0?"PASS":"HOLD")+" / bindings="+bound+"/4 / render="+passed+
                    "/2 / all six wrapper pass names retained / shadow and META parity not measured / synthetic DX11 only");
            }
            catch(Exception e){Debug.LogError("NN OUTLINE FIXTURE HOLD / "+e);}
            finally{Application.logMessageReceived-=callback;foreach(var m in new[]{a,b,control})if(m)Object.DestroyImmediate(m);}
        }

        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/Optimizer アウトライン適合性調査")]
        static void Audit()
        {
            var root=Selection.activeGameObject;
            if(!root){Debug.LogWarning("NN OUTLINE AVATAR HOLD / select avatar root");return;}
            try
            {
                RequireDX11();
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.shader&&m.shader.name==Source).Distinct().ToArray();
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                var target=Shader.Find(Target);int candidate=0;
                foreach(var m in mats)
                {
                    string error=CheckStatic(m,target);
                    var risks=NNOptimizerPlanner.ClipRisks(m,clips,false,true);
                    bool block=renderers.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock());
                    bool ok=error==null&&risks.Count==0&&!block;
                    if(ok)
                    {
                        Material copy=null;
                        try{copy=Copy(m,target);}
                        catch(Exception e){error=e.Message;ok=false;}
                        finally{if(copy)Object.DestroyImmediate(copy);}
                    }
                    if(ok)candidate++;
                    Debug.Log("NN OUTLINE MATERIAL "+(ok?"CANDIDATE":"HOLD")+" / "+m.name+" / "+(error??"static OK")+" / animation risks="+risks.Count+
                        " / property block="+block+" / read-only",m);
                }
                Debug.Log("NN OUTLINE AVATAR AUDIT / outline mats="+mats.Length+" / candidate="+candidate+" / hold="+(mats.Length-candidate)+
                    " / clips="+clips.Length+" / no conversion / runtime and build-generated animation not covered");
            }
            catch(Exception e){Debug.LogError("NN OUTLINE AVATAR HOLD / "+e);}
        }
    }
}
#endif
