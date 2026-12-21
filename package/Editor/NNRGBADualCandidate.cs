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
    // Temporary synthetic comparison only. Never changes source materials/importers or assigns a candidate to an avatar.
    internal static class NNRGBADualCandidate
    {
        static readonly string[] Modes={"opaque","cutout","transparent"};
        internal static readonly string[] Sources={"NN/NNToon Shader","Hidden/NNToonCutout","Hidden/NNToonTransparent","Hidden/NNToonTwoPassTransparentOutline"};
        internal static readonly string[] Targets={"Hidden/NNToonRGBADualOpaqueCandidate","Hidden/NNToonRGBADualCutoutCandidate","Hidden/NNToonRGBADualTransparentCandidate","Hidden/NNToonRGBADualTwoPassOutlineCandidate"};
        static readonly string[] Albedo="RGBA".Select(c=>"_NNPoiRGBA"+c+"AlbedoTex").ToArray();
        static readonly string[] Normal="RGBA".Select(c=>"_NNPoiRGBA"+c+"NormalMap").ToArray();
        const string AA="_NNPoiRGBAAlbedoArray",NA="_NNPoiRGBANormalArray";
        static ShaderData.VariantCompileInfo Compile(string name,string passName)
        {
            var shader=Shader.Find(name);
            if(!shader||!shader.isSupported)throw new InvalidOperationException("unsupported "+name);
            var sub=ShaderUtil.GetShaderData(shader).GetSubshader(0);
            for(int i=0;i<sub.PassCount;i++)
            {
                var p=sub.GetPass(i);if(p.Name!=passName)continue;
                var info=p.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment,new[]{"DIRECTIONAL"},
                    UnityEditor.Rendering.ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,Graphics.activeTier);
                if(!info.Success||info.ShaderData==null||info.ShaderData.Length==0||info.TextureBindings==null)
                    throw new InvalidOperationException("compile failed "+name+"/"+passName+" / "+string.Join(" | ",info.Messages==null?Array.Empty<string>():info.Messages.Select(m=>m.message)));
                return info;
            }
            throw new InvalidOperationException("missing pass "+passName);
        }
        static bool Binding(string mode,string pass)
        {
            string provider="Hidden/NNToon_ltspass_"+mode;
            var a=Compile(provider,pass);var b=Compile(provider+"_rgba_dual_candidate",pass);
            var old=new HashSet<string>(a.TextureBindings.Select(x=>x.Name));var next=new HashSet<string>(b.TextureBindings.Select(x=>x.Name));
            int ac=a.TextureBindings.Select(x=>x.Index).Distinct().Count(),bc=b.TextureBindings.Select(x=>x.Index).Distinct().Count();
            bool outline=pass.Contains("OUTLINE");
            var expected=new HashSet<string>(old);expected.ExceptWith(Albedo);expected.ExceptWith(Normal);expected.Add(AA);if(!outline)expected.Add(NA);
            bool ok=Albedo.All(old.Contains)&&(outline?!Normal.Any(old.Contains):Normal.All(old.Contains))&&!old.Contains(AA)&&!old.Contains(NA)&&
                expected.SetEquals(next)&&ac-bc==(outline?3:6)&&bc<=64;
            Debug.Log("NN RGBA DUAL BINDINGS "+(ok?"PASS":"HOLD")+" / "+mode+" / "+pass+" / "+ac+" -> "+bc+" / removed="+string.Join(",",old.Except(next))+" / added="+string.Join(",",next.Except(old)));
            return ok;
        }
        static float Diff(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        static bool Valid(Color c)=>!(float.IsNaN(c.r)||float.IsNaN(c.g)||float.IsNaN(c.b)||float.IsNaN(c.a)||float.IsInfinity(c.r)||float.IsInfinity(c.g)||float.IsInfinity(c.b)||float.IsInfinity(c.a));
        static bool ErrorColor(Color c)=>(c.r>.9f&&c.b>.9f&&c.g<.02f)||(c.r<.02f&&c.g>.9f&&c.b>.9f);
        static Color[] Grab(Material m,bool reverse=false)
        {
            var t=NNTransparentOptimizerCandidate.Capture(m,m,reverse);
            try{return t.GetPixels();}finally{Object.DestroyImmediate(t);}
        }
        static void Toggle(Material m,string p,int v){if(m.HasProperty(p))NNScalarMaskPackingCandidate.SetToggle(m,p,v);}
        internal static Material Copy(Material a,Shader shader,Texture2DArray ca,Texture2DArray na)
        {
            var b=NNGlobalMaskArrayBuilder.CopyTyped(a,shader);
            try
            {
                b.SetOverrideTag("RenderType",a.GetTag("RenderType",false));
                for(int i=0;i<a.passCount;i++){string n=a.GetPassName(i);if(string.IsNullOrEmpty(n))continue;if(b.FindPass(n)<0)throw new InvalidOperationException("pass mismatch "+n);b.SetShaderPassEnabled(n,a.GetShaderPassEnabled(n));}
                b.SetTexture(AA,ca);b.SetTexture(NA,na);return b;
            }
            catch{Object.DestroyImmediate(b);throw;}
        }
        // Capture immutable values directly from the object being saved.
        // A second Material constructor is not a serialization oracle.
        static Dictionary<string,object> Snapshot(Material m)
        {
            var d=new Dictionary<string,object>();
            d["shader"]=m.shader;d["renderQueue"]=m.renderQueue;
            d["RenderType"]=m.GetTag("RenderType",false);
            d["instancing"]=m.enableInstancing;d["doubleSidedGI"]=m.doubleSidedGI;
            d["GIFlags"]=m.globalIlluminationFlags;
            d["keywords"]=string.Join("|",m.shaderKeywords.OrderBy(k=>k,StringComparer.Ordinal));
            for(int i=0;i<m.passCount;i++)
            {
                string n=m.GetPassName(i);
                d["passName/"+i]=n;
                if(!string.IsNullOrEmpty(n))d["passEnabled/"+n]=m.GetShaderPassEnabled(n);
            }
            for(int i=0;i<m.shader.GetPropertyCount();i++)
            {
                string p=m.shader.GetPropertyName(i),k="property/"+p;
                var type=m.shader.GetPropertyType(i);d[k+"/type"]=type;
                switch(type)
                {
                    case ShaderPropertyType.Color:d[k]=m.GetColor(p);break;
                    case ShaderPropertyType.Vector:d[k]=m.GetVector(p);break;
                    case ShaderPropertyType.Int:d[k]=m.GetInteger(p);break;
                    case ShaderPropertyType.Range:
                    case ShaderPropertyType.Float:d[k]=m.GetFloat(p);break;
                    case ShaderPropertyType.Texture:
                        d[k]=m.GetTexture(p);d[k+"/scale"]=m.GetTextureScale(p);
                        d[k+"/offset"]=m.GetTextureOffset(p);break;
                    default:throw new InvalidOperationException("unknown property type "+p);
                }
            }
            return d;
        }
        static bool EqualValue(object a,object b)
        {
            if(a is Object||b is Object)return (a as Object)==(b as Object);
            return object.Equals(a,b);
        }
        static string Describe(object value)
        {
            if(value is Object o)return o?o.name+" ("+AssetDatabase.GetAssetPath(o)+", instance="+o.GetInstanceID()+")":"null/destroyed";
            if(value is float f)return f.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
            if(value is Vector2 v)return "("+v.x.ToString("R")+", "+v.y.ToString("R")+")";
            if(value is Vector4 v4)return "("+v4.x.ToString("R")+", "+v4.y.ToString("R")+", "+v4.z.ToString("R")+", "+v4.w.ToString("R")+")";
            if(value is Color c)return "("+c.r.ToString("R")+", "+c.g.ToString("R")+", "+c.b.ToString("R")+", "+c.a.ToString("R")+")";
            return value==null?"null":value.ToString();
        }
        static bool CompareSnapshot(Dictionary<string,object> before,Dictionary<string,object> after,string label)
        {
            int mismatches=0;
            foreach(string key in before.Keys.Union(after.Keys).OrderBy(k=>k,StringComparer.Ordinal))
            {
                bool hasA=before.TryGetValue(key,out object a),hasB=after.TryGetValue(key,out object b);
                if(hasA&&hasB&&EqualValue(a,b))continue;
                mismatches++;
                Debug.Log("NN RGBA SAVE DIFF / "+label+" / "+key+" / before="+(hasA?Describe(a):"<missing>")+" / after="+(hasB?Describe(b):"<missing>"));
            }
            Debug.Log("NN RGBA SAVE SNAPSHOT "+(mismatches==0?"PASS":"HOLD")+" / "+label+" / compared="+before.Count+" / differences="+mismatches);
            return mismatches==0;
        }
        internal static bool Render(int mode,Texture2D[] colors,Texture2D[] normals,Texture2D mask,Texture2DArray ca,Texture2DArray na,string savePath=null,string label="synthetic")
        {
            Material a=null,b=null;
            try
            {
                var source=Shader.Find(Sources[mode]);var target=Shader.Find(Targets[mode]);
                if(!source||!source.isSupported||!target||!target.isSupported)throw new InvalidOperationException("wrapper unsupported");
                a=new Material(source);
                Toggle(a,"_TransparentMode",mode==0?0:mode==1?1:2);
                Toggle(a,"_UseOutline",mode==3?1:0);Toggle(a,"_UseShadow",1);Toggle(a,"_UseReflection",0);
                Toggle(a,"_Cull",(int)CullMode.Back);Toggle(a,"_ZWrite",mode<2?1:0);
                if(mode>=2){Toggle(a,"_PreZWrite",0);Toggle(a,"_PreCull",(int)CullMode.Front);Toggle(a,"_OutlineZWrite",0);a.renderQueue=(int)RenderQueue.Transparent;a.SetOverrideTag("RenderType","Transparent");}
                a.SetTexture("_MainTex",Texture2D.whiteTexture);a.SetColor("_Color",new Color(.65f,.6f,.55f,mode<2?1:.65f));a.SetFloat("_Cutoff",.2f);
                if(a.HasProperty("_SubpassCutoff"))a.SetFloat("_SubpassCutoff",.1f);
                if(mode==3){Toggle(a,"_NNPoiOutlineEnabled",1);a.SetTexture("_OutlineTex",Texture2D.whiteTexture);a.SetColor("_OutlineColor",new Color(.3f,.2f,.4f,.7f));a.SetFloat("_OutlineWidth",.07f);}
                Toggle(a,"_NNPoiRGBAEnabled",1);Toggle(a,"_NNPoiRGBATextureEnabled",1);Toggle(a,"_NNPoiRGBANormalEnabled",1);
                a.SetTexture("_NNPoiRGBAMask",mask);
                for(int i=0;i<4;i++)
                {
                    string p="_NNPoiRGBA"+"RGBA"[i];
                    a.SetTexture(Albedo[i],colors[i]);a.SetTextureScale(Albedo[i],new Vector2(1+i*.15f,1+i*.1f));a.SetTextureOffset(Albedo[i],new Vector2(i*.1f,0));
                    a.SetTexture(Normal[i],normals[i]);a.SetColor(p+"Color",new Color(.8f,.85f,.9f,.7f));
                    a.SetFloat(p+"Blend",0);a.SetFloat(p+"TextureWeight",1);a.SetFloat(p+"NormalStrength",.75f);
                }
                b=Copy(a,target,ca,na);
                bool saveOK=true;
                if(!string.IsNullOrEmpty(savePath))
                {
                    string id=label+" / "+Sources[mode];
                    // Record render and property state before any serialization; report clone differences separately.
                    var before=Snapshot(b);
                    var clone=new Material(b);
                    try{CompareSnapshot(before,Snapshot(clone),id+" / clone diagnostic only");}
                    finally{Object.DestroyImmediate(clone);}
                    var preSave=Grab(b);
                    AssetDatabase.CreateAsset(b,savePath);
                    AssetDatabase.SaveAssetIfDirty(b);
                    AssetDatabase.ImportAsset(savePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                    b=AssetDatabase.LoadAssetAtPath<Material>(savePath);
                    if(!b)throw new InvalidOperationException("saved material missing");
                    saveOK=CompareSnapshot(before,Snapshot(b),id+" / reimport");
                    bool refs=b.GetTexture(AA)==ca&&b.GetTexture(NA)==na;
                    if(!refs)throw new InvalidOperationException("saved array reference mismatch");
                    var postSave=Grab(b);
                    float saveMax=0;int saveInvalid=0;
                    for(int i=0;i<preSave.Length;i++)
                    {
                        if(!Valid(preSave[i])||!Valid(postSave[i])){saveInvalid++;continue;}
                        saveMax=Mathf.Max(saveMax,Diff(preSave[i],postSave[i]));
                    }
                    bool imageOK=saveMax<=.001f&&saveInvalid==0;
                    saveOK=saveOK&&imageOK;
                    Debug.Log("NN RGBA IMPORTED COPY "+(saveOK?"PASS":"HOLD")+" / "+id+" / "+savePath+" / save max="+saveMax.ToString("F6")+" / invalid="+saveInvalid);
                    // A failed save gate must not prevent independent render diagnostics, but cannot pass overall.
                }
                var x=Grab(a);var y=Grab(b);var r=Grab(b);
                Toggle(a,"_NNPoiRGBATextureEnabled",0);var offA=Grab(a);Toggle(a,"_NNPoiRGBATextureEnabled",1);
                Toggle(a,"_NNPoiRGBANormalEnabled",0);var offN=Grab(a);Toggle(a,"_NNPoiRGBANormalEnabled",1);
                float max=0,repeat=0;int invalid=0,visible=0,error=0,effectA=0,effectN=0;
                for(int i=0;i<x.Length;i++)
                {
                    if(!Valid(x[i])||!Valid(y[i])||!Valid(r[i])||!Valid(offA[i])||!Valid(offN[i])){invalid++;continue;}
                    max=Mathf.Max(max,Diff(x[i],y[i]));repeat=Mathf.Max(repeat,Diff(y[i],r[i]));
                    if(ErrorColor(x[i])||ErrorColor(y[i])||ErrorColor(r[i]))error++;
                    if(Diff(x[i],x[0])>.02f)visible++;
                    if(Diff(x[i],offA[i])>.005f)effectA++;
                    if(Diff(x[i],offN[i])>.005f)effectN++;
                }
                bool ok=max<=.001f&&repeat<=.001f&&invalid==0&&error==0&&visible>500&&effectA>100&&effectN>100;
                Debug.Log("NN RGBA DUAL RENDER "+(ok?"PASS":"HOLD")+" / "+label+" / "+Sources[mode]+" / max="+max.ToString("F6")+" / repeat="+repeat.ToString("F6")+" / visible="+visible+" / invalid="+invalid+" / error colors="+error+" / albedo effect="+effectA+" / normal effect="+effectN);
                return ok&&saveOK;
            }
            finally{if(a)Object.DestroyImmediate(a);if(b&&!EditorUtility.IsPersistent(b))Object.DestroyImmediate(b);}
        }
        internal static void Run()
        {
            if(!EditorUtility.DisplayDialog("NN RGBA Array","DX11検証用。元のマテリアル・インポート設定は変更しません。","実行","キャンセル"))return;
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||GraphicsSettings.currentRenderPipeline!=null||EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64||!SystemInfo.supports2DArrayTextures)
            {Debug.Log("NN RGBA DUAL HOLD / DX11 Built-in Windows64 and array support required");return;}
            int bindings=0,renders=0,tested=0;var owned=new List<Object>();var errors=new List<string>();
            Application.LogCallback callback=(m,t,l)=>{if(l==LogType.Error||l==LogType.Exception||l==LogType.Assert||m.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0||m.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0)errors.Add(m);};
            Application.logMessageReceived+=callback;
            try
            {
                Debug.Log("NN RGBA DUAL / alpha.120 / temporary only");
                foreach(string mode in Modes)
                foreach(string pass in (mode=="transparent"?new[]{"FORWARD_BACK","FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"}:new[]{"FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"}))
                {
                    tested++;try{if(Binding(mode,pass))bindings++;}catch(Exception e){Debug.Log("NN RGBA DUAL BINDINGS HOLD / "+mode+"/"+pass+" / "+e.Message);}
                }
                const int size=16;
                var ca=new Texture2DArray(size,size,4,TextureFormat.RGBA32,false,true);owned.Add(ca);
                var na=new Texture2DArray(size,size,4,TextureFormat.RGBA32,false,true);owned.Add(na);
                var mask=new Texture2D(size,size,TextureFormat.RGBA32,false,true);owned.Add(mask);
                var mc=new Color32[size*size];var colors=new Texture2D[4];var normals=new Texture2D[4];
                for(int i=0;i<mc.Length;i++)mc[i]=new Color32((byte)(60+i%size*10),(byte)(80+i/size*8),130,110);
                mask.SetPixels32(mc);mask.Apply(false,false);
                for(int slice=0;slice<4;slice++)
                {
                    var c=new Color32[size*size];var n=new Color32[size*size];
                    for(int i=0;i<c.Length;i++)
                    {
                        c[i]=new Color32((byte)(70+slice*35),(byte)(95+(i%size)*7),(byte)(210-slice*30),255);
                        byte nx=(byte)(150+slice*12+(i%size)%4*5),ny=(byte)(105+slice*10+(i/size)%4*5);
                        n[i]=new Color32(255,ny,235,nx); // synthetic packed RGBA, not a certified imported normal encoding
                    }
                    colors[slice]=new Texture2D(size,size,TextureFormat.RGBA32,false,true);owned.Add(colors[slice]);
                    normals[slice]=new Texture2D(size,size,TextureFormat.RGBA32,false,true);owned.Add(normals[slice]);
                    colors[slice].SetPixels32(c);colors[slice].Apply(false,false);
                    normals[slice].SetPixels32(n);normals[slice].Apply(false,false);
                    ca.SetPixels32(c,slice);na.SetPixels32(n,slice);
                }
                ca.Apply(false,false);na.Apply(false,false);
                foreach(var t in owned.OfType<Texture>()){t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Repeat;}
                for(int mode=0;mode<Sources.Length;mode++)
                    try{if(Render(mode,colors,normals,mask,ca,na))renders++;}catch(Exception e){Debug.Log("NN RGBA DUAL RENDER HOLD / "+Sources[mode]+" / "+e.Message);}
            }
            catch(Exception e){Debug.Log("NN RGBA DUAL HOLD / "+e);}
            finally
            {
                Application.logMessageReceived-=callback;
                foreach(var o in owned)if(o)Object.DestroyImmediate(o);
                Debug.Log("NN RGBA DUAL COMPLETE "+(bindings==13&&renders==4&&errors.Count==0?"PASS":"HOLD")+" / bindings="+bindings+"/"+tested+" / renders="+renders+"/4 / errors="+errors.Count+" / synthetic only; no import compatibility, saved copies, VRChat or GPU timing tested");
                foreach(string e in errors.Distinct().Take(10))Debug.Log("NN RGBA DUAL OBSERVED ERROR / "+e);
            }
        }
    }
}
#endif
