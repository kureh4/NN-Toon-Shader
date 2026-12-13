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
    // Experimental transparent wrappers; no production assignment or saving.
    internal static class NNTransparentOptimizerCandidate
    {
        static readonly string[] Sources={"Hidden/NNToonTransparent","Hidden/NNToonTwoPassTransparentOutline"};
        static readonly string[] Targets={"Hidden/NNToonOptimizerTransparentCandidate","Hidden/NNToonOptimizerTwoPassTransparentOutlineCandidate"};
        const string NativePass="Hidden/NNToon_ltspass_transparent", OptimizedPass="Hidden/NNToon_ltspass_transparent_opt_candidate";
        static string[] Passes(int profile)=>profile==0?new[]{"FORWARD","FORWARD_ADD","SHADOW_CASTER","META"}:new[]{"FORWARD_BACK","FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE","SHADOW_CASTER_OUTLINE","META"};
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
        static string CheckStatic(Material m,Shader target,int profile)
        {
            if(!m||!m.shader||m.shader.name!=Sources[profile])return "transparent profile mismatch";
            if(!target||!target.isSupported)return "candidate shader unsupported";
            var active=Switches.Where(p=>!IsOff(m,p)).ToArray();
            if(active.Length>0)return "enabled or missing switches: "+string.Join(",",active);
            if(m.shaderKeywords.Any(k=>!target.keywordSpace.FindKeyword(k).isValid))return "keyword mismatch";
            if(Passes(profile).Any(p=>m.FindPass(p)<0))return "source pass missing";
            return null;
        }
        static Material Copy(Material m,Shader target,int profile)
        {
            string error=CheckStatic(m,target,profile);if(error!=null)throw new InvalidOperationException(error);
            var copy=NNGlobalMaskArrayBuilder.CopyTyped(m,target);
            try
            {
                foreach(string p in Passes(profile))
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
                copy.SetOverrideTag("RenderType",m.GetTag("RenderType",false));
                if(copy.renderQueue!=m.renderQueue || copy.GetTag("RenderType",false)!=m.GetTag("RenderType",false))throw new InvalidOperationException("queue/tag mismatch");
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

        static Texture2D Capture(Material front,Material back,bool reverse)
        {
            var scene=UnityEditor.SceneManagement.EditorSceneManager.NewPreviewScene();
            var previous=RenderTexture.active;
            RenderTexture rt=null;Texture2D result=null;
            try
            {
                var go=new GameObject("NN Transparent Camera",typeof(Camera));
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go,scene);
                var cam=go.GetComponent<Camera>();cam.scene=scene;cam.enabled=false;
                cam.transform.position=new Vector3(0,0,-3);cam.orthographic=true;cam.orthographicSize=.8f;
                cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.04f,.04f,.04f,1);
                cam.renderingPath=RenderingPath.Forward;cam.allowHDR=true;cam.allowMSAA=false;
                for(int i=0;i<2;i++)
                {
                    var lightGO=new GameObject("NN Transparent Light",typeof(Light));
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightGO,scene);
                    lightGO.transform.rotation=Quaternion.Euler(i==0?35:15,i==0?-35:150,0);
                    var light=lightGO.GetComponent<Light>();light.type=LightType.Directional;light.intensity=i==0?.8f:.1f;
                    light.renderMode=LightRenderMode.ForcePixel;light.shadows=LightShadows.None;
                }
                for(int i=0;i<2;i++)
                {
                    var sphere=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(sphere,scene);
                    sphere.transform.position=new Vector3(i==0?-.18f:.18f,0,(i==0)^reverse?-.15f:.15f);
                    sphere.transform.localScale=Vector3.one*.9f;
                    var renderer=sphere.GetComponent<Renderer>();renderer.sharedMaterial=i==0?front:back;
                    renderer.lightProbeUsage=LightProbeUsage.Off;renderer.reflectionProbeUsage=ReflectionProbeUsage.Off;
                }
                rt=new RenderTexture(256,256,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
                rt.antiAliasing=1;rt.useMipMap=false;if(!rt.Create())throw new InvalidOperationException("HDR target unavailable");
                cam.targetTexture=rt;
                bool old=ShaderUtil.allowAsyncCompilation;
                try{ShaderUtil.allowAsyncCompilation=false;cam.Render();}finally{ShaderUtil.allowAsyncCompilation=old;}
                RenderTexture.active=rt;
                result=new Texture2D(256,256,TextureFormat.RGBAFloat,false,true);
                result.ReadPixels(new Rect(0,0,256,256),0,0);result.Apply(false,false);cam.targetTexture=null;
                return result;
            }
            catch{if(result)Object.DestroyImmediate(result);throw;}
            finally{RenderTexture.active=previous;UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene);if(rt){rt.Release();Object.DestroyImmediate(rt);}}
        }
        static void Configure(Material m,int profile,Color color)
        {
            foreach(string p in Switches)NNScalarMaskPackingCandidate.SetToggle(m,p,0);
            NNScalarMaskPackingCandidate.SetToggle(m,"_TransparentMode",2);
            NNScalarMaskPackingCandidate.SetToggle(m,"_UseOutline",profile);
            NNScalarMaskPackingCandidate.SetToggle(m,"_ZWrite",0);
            NNScalarMaskPackingCandidate.SetToggle(m,"_PreZWrite",0);
            NNScalarMaskPackingCandidate.SetToggle(m,"_PreCull",(int)CullMode.Front);
            NNScalarMaskPackingCandidate.SetToggle(m,"_Cull",(int)CullMode.Back);
            NNScalarMaskPackingCandidate.SetToggle(m,"_OutlineZWrite",0);
            m.renderQueue=(int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType","Transparent");
            m.SetFloat("_Cutoff",.01f);m.SetFloat("_SubpassCutoff",.01f);
            m.SetTexture("_MainTex",Texture2D.whiteTexture);m.SetColor("_Color",color);
            m.SetTexture("_OutlineTex",Texture2D.whiteTexture);m.SetColor("_OutlineColor",new Color(.8f,.1f,.2f,.65f));m.SetFloat("_OutlineWidth",.12f);
        }
        static int Changed(Color[] a,Color[] b,float threshold)=>a.Zip(b,(x,y)=>Diff(x,y)>threshold?1:0).Sum();
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/Optimizer 透明描画検証")]
        static void Validate()
        {
            if(!EditorUtility.DisplayDialog("NN Transparent","検証用プロジェクトで実行してください。元データは変更しません。","実行","キャンセル"))return;
            var errors=new List<string>();
            Application.LogCallback callback=(msg,trace,type)=>{if(type==LogType.Error||type==LogType.Assert||type==LogType.Exception||
                msg.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0||msg.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0)errors.Add(msg);};
            Application.logMessageReceived+=callback;
            try
            {
                RequireDX11();
                int bindings=0,render=0;
                foreach(string p in Passes(1).Take(5))
                {
                    var x=Compile(NativePass,p);var y=Compile(OptimizedPass,p);
                    var old=new HashSet<string>(x.TextureBindings.Select(t=>t.Name));var after=new HashSet<string>(y.TextureBindings.Select(t=>t.Name));
                    int ac=x.TextureBindings.Select(t=>t.Index).Distinct().Count(),bc=y.TextureBindings.Select(t=>t.Index).Distinct().Count();
                    bool ok=bc<=ac&&after.IsSubsetOf(old)&&((p=="FORWARD"||p=="FORWARD_ADD")?bc<ac:true);
                    if(ok)bindings++;
                    Debug.Log("NN TRANSPARENT BINDINGS "+(ok?"PASS":"HOLD")+" / "+p+" / "+ac+" -> "+bc+" / removed="+string.Join(",",old.Except(after)));
                }
                for(int profile=0;profile<2;profile++)
                {
                    Material a=null,b=null,c=null,d=null,alphaControl=null,outlineControl=null;
                    var textures=new List<Texture2D>();
                    try
                    {
                        var source=Shader.Find(Sources[profile]);var target=Shader.Find(Targets[profile]);
                        if(!source||!target||!source.isSupported||!target.isSupported)throw new InvalidOperationException("wrapper unsupported");
                        a=new Material(source);b=new Material(source);
                        Configure(a,profile,new Color(.25f,.45f,.85f,.35f));Configure(b,profile,new Color(.85f,.3f,.15f,.65f));
                        c=Copy(a,target,profile);d=Copy(b,target,profile);
                        alphaControl=new Material(a);var col=a.GetColor("_Color");col.a=.95f;alphaControl.SetColor("_Color",col);
                        outlineControl=new Material(a);outlineControl.SetFloat("_OutlineWidth",0);
                        Texture2D Grab(Material x,Material y,bool reverse){var t=Capture(x,y,reverse);textures.Add(t);return t;}
                        var native0=Grab(a,b,false).GetPixels();var native1=Grab(a,b,true).GetPixels();
                        var alpha=Grab(alphaControl,b,false).GetPixels();var outline=Grab(outlineControl,b,false).GetPixels();
                        int orderEffect=Changed(native0,native1,.01f),alphaEffect=Changed(native0,alpha,.01f),outlineEffect=Changed(native0,outline,.01f);
                        for(int direction=0;direction<2;direction++)
                        {
                            var x=direction==0?native0:native1;var y=Grab(c,d,direction!=0).GetPixels();var r=Grab(c,d,direction!=0).GetPixels();
                            float max=0,repeat=0;int invalid=0,visible=0;
                            for(int i=0;i<x.Length;i++)
                            {
                                if(!Valid(x[i])||!Valid(y[i])||!Valid(r[i])||!Valid(alpha[i])||!Valid(outline[i])){invalid++;continue;}
                                max=Mathf.Max(max,Diff(x[i],y[i]));repeat=Mathf.Max(repeat,Diff(y[i],r[i]));
                                if(Diff(x[i],x[0])>.02f)visible++;
                            }
                            bool ok=invalid==0&&visible>500&&orderEffect>20&&alphaEffect>20&&(profile==0||outlineEffect>20)&&max<=.001f&&repeat<=.001f&&errors.Count==0;
                            if(ok)render++;
                            Debug.Log("NN TRANSPARENT RENDER "+(ok?"PASS":"HOLD")+" / "+Sources[profile]+" / reversed="+(direction!=0)+
                                " / max="+max.ToString("F6")+" / repeat="+repeat.ToString("F6")+" / alpha effect="+alphaEffect+" / order effect="+orderEffect+
                                " / outline effect="+outlineEffect+" / visible="+visible+" / invalid="+invalid+" / errors="+errors.Count);
                        }
                    }
                    finally{foreach(var t in textures)if(t)Object.DestroyImmediate(t);foreach(var m in new[]{a,b,c,d,alphaControl,outlineControl})if(m)Object.DestroyImmediate(m);}
                }
                Debug.Log("NN TRANSPARENT FIXTURE "+(bindings==5&&render==4&&errors.Count==0?"PASS":"HOLD")+" / bindings="+bindings+"/5 / render="+render+
                    "/4 / alpha and overlap order controls / shadow and META output not tested / synthetic DX11 only");
            }
            catch(Exception e){Debug.LogError("NN TRANSPARENT FIXTURE HOLD / "+e);}
            finally{Application.logMessageReceived-=callback;}
        }
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/Optimizer 透明描画適合性調査")]
        static void Audit()
        {
            var root=Selection.activeGameObject;
            if(!root){Debug.LogWarning("NN TRANSPARENT AVATAR HOLD / select avatar root");return;}
            try
            {
                RequireDX11();
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.shader&&Sources.Contains(m.shader.name)).Distinct().ToArray();
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                int count=0;
                foreach(var m in mats)
                {
                    int profile=Array.IndexOf(Sources,m.shader.name);var target=Shader.Find(Targets[profile]);
                    string error=CheckStatic(m,target,profile);var risks=NNOptimizerPlanner.ClipRisks(m,clips,false,true);
                    bool block=renderers.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock());bool ok=error==null&&risks.Count==0&&!block;
                    if(ok)
                    {
                        Material copy=null;
                        try{copy=Copy(m,target,profile);}
                        catch(Exception e){error=e.Message;ok=false;}
                        finally{if(copy)Object.DestroyImmediate(copy);}
                    }
                    if(ok)count++;
                    Debug.Log("NN TRANSPARENT MATERIAL "+(ok?"CANDIDATE":"HOLD")+" / "+m.name+" / "+m.shader.name+" / "+(error??"static OK")+
                        " / queue="+m.renderQueue+" / animation risks="+risks.Count+" / property block="+block,m);
                }
                Debug.Log("NN TRANSPARENT AVATAR AUDIT / mats="+mats.Length+" / candidate="+count+" / hold="+(mats.Length-count)+
                    " / clips="+clips.Length+" / read-only / no conversion / generated animation not covered");
            }
            catch(Exception e){Debug.LogError("NN TRANSPARENT AVATAR HOLD / "+e);}
        }
    }
}
#endif
