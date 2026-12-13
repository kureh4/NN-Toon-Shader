#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace NekoNeko.NNToon
{
    // Unreleased experiment. No material/renderer/asset changes, no automatic conversion.
    internal static class NNScalarMaskPackingCandidate
    {
        internal static readonly string[] Properties = {
            "_MainColorAdjustMask", "_Main2ndBlendMask", "_Main3rdBlendMask", "_RimShadeMask"
        };
        internal const string CandidateShader = "Hidden/NNToonScalarMaskCandidate";

        internal static Texture2D Pack(Texture2D[] layers)
        {
            if(layers==null || layers.Length!=4) throw new ArgumentException("Four masks required");
            var first=layers.FirstOrDefault(t=>t);
            int w=first?first.width:1, h=first?first.height:1, mips=first?first.mipmapCount:1;
            if(QualitySettings.globalTextureMipmapLimit!=0) throw new InvalidOperationException("Mipmap limit must be zero for this experiment");
            foreach(var t in layers)
            {
                if(!t)continue;
                // Alpha is not sRGB-decoded, so only linear UNorm sources may enter this first candidate.
                if(!t.isReadable || t.format!=TextureFormat.RGBA32 || t.graphicsFormat!=GraphicsFormat.R8G8B8A8_UNorm)
                    throw new InvalidOperationException("Readable linear RGBA32 required: "+t.name);
                if(t.width!=w || t.height!=h || t.mipmapCount!=mips ||
                   t.filterMode!=first.filterMode || t.wrapModeU!=first.wrapModeU || t.wrapModeV!=first.wrapModeV ||
                   t.anisoLevel!=first.anisoLevel || t.mipMapBias!=first.mipMapBias)
                    throw new InvalidOperationException("Resolution/mips/sampling mismatch: "+t.name);
                var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                if(importer && importer.streamingMipmaps)
                    throw new InvalidOperationException("Streaming mipmaps not supported in this candidate");
            }
            var packed=new Texture2D(w,h,TextureFormat.RGBA32,mips>1,true);
            try
            {
                if(packed.mipmapCount!=mips || packed.graphicsFormat!=GraphicsFormat.R8G8B8A8_UNorm)
                    throw new InvalidOperationException("Packed format/mip structure mismatch");
                if(first)
                {
                    packed.filterMode=first.filterMode;packed.wrapModeU=first.wrapModeU;packed.wrapModeV=first.wrapModeV;
                    packed.anisoLevel=first.anisoLevel;packed.mipMapBias=first.mipMapBias;
                }
                for(int mip=0;mip<mips;mip++)
                {
                    int length=Mathf.Max(1,w>>mip)*Mathf.Max(1,h>>mip);
                    var raw=new Color32[4][];
                    for(int channel=0;channel<4;channel++)
                    {
                        if(!layers[channel])continue;
                        raw[channel]=layers[channel].GetPixelData<Color32>(mip).ToArray();
                        if(raw[channel].Length!=length)throw new InvalidOperationException("Unexpected mip data length");
                    }
                    var result=new Color32[length];
                    for(int i=0;i<length;i++)
                        result[i]=new Color32(raw[0]==null?(byte)255:raw[0][i].r,raw[1]==null?(byte)255:raw[1][i].r,
                            raw[2]==null?(byte)255:raw[2][i].r,raw[3]==null?(byte)255:raw[3][i].r);
                    packed.SetPixelData(result,mip);
                }
                packed.Apply(false,false);
                return packed;
            }
            catch{UnityEngine.Object.DestroyImmediate(packed);throw;}
        }

        // Test only in a disposable project; no use of selected avatar or material assets.
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/マスク統合 描画検証")]
        private static void RenderTest()
        {
            if(!EditorUtility.DisplayDialog("Development only","複製・検証専用プロジェクトでのみ実行してください。描画エラーを検出した場合は中断します。","検証専用プロジェクトで実行","キャンセル"))return;
            var masks=new Texture2D[4];
            Texture2D packed=null;
            Material source=null,candidate=null,control=null;
            var errors=new System.Collections.Generic.List<string>();
            Application.LogCallback callback=(message,stack,type)=>{
                if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert||
                    message.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0||
                    message.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0)
                    errors.Add(message);
            };
            int passed=0;
            Application.logMessageReceived+=callback;
            try
            {
                if(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline!=null||
                    SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
                    throw new InvalidOperationException("Built-in DX11 required");
                var original=Shader.Find(NNGlobalMaskArrayBuilder.OriginalShader);
                var target=Shader.Find(CandidateShader);
                if(!original||!target||!original.isSupported||!target.isSupported)
                    throw new InvalidOperationException("Shader unsupported");
                for(int ch=0;ch<4;ch++)
                {
                    var t=new Texture2D(16,16,TextureFormat.RGBA32,false,true);
                    masks[ch]=t;t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Repeat;
                    var pixels=new Color32[256];
                    for(int y=0;y<16;y++)for(int x=0;x<16;x++)
                        pixels[y*16+x]=new Color32((byte)(20+((x*(ch+3)*7+y*(7-ch)*3+ch*43)%190)),0,0,255);
                    t.SetPixelData(pixels,0);t.Apply(false,false);
                }
                packed=Pack(masks);
                var rotation=Quaternion.Euler(35,-35,0);
                for(int mode=0;mode<6;mode++)
                {
                    if(errors.Count!=0)throw new InvalidOperationException("Editor shader error: "+errors[0]);
                    source=new Material(original);
                    source.SetTexture("_MainTex",Texture2D.whiteTexture);
                    source.SetColor("_Color",new Color(.25f,.45f,.65f,1));
                    SetToggle(source,"_UseShadow",0);
                    source.SetVector("_MainTexHSVG",mode==0||mode==4||mode==5?new Vector4(.3f,.7f,.75f,1):new Vector4(0,1,1,1));
                    SetToggle(source,"_UseMain2ndTex",mode==1||mode==4||mode==5?1:0);
                    SetToggle(source,"_UseMain3rdTex",mode==2||mode==4||mode==5?1:0);
                    SetToggle(source,"_UseRimShade",mode==3||mode==4||mode==5?1:0);
                    source.SetTexture("_Main2ndTex",Texture2D.whiteTexture);
                    source.SetTexture("_Main3rdTex",Texture2D.whiteTexture);
                    source.SetColor("_Color2nd",new Color(.8f,.15f,.3f,.7f));
                    source.SetColor("_Color3rd",new Color(.1f,.85f,.25f,.6f));
                    source.SetColor("_RimShadeColor",new Color(.1f,.2f,.4f,1));
                    source.SetFloat("_RimShadeBorder",.15f);
                    source.SetFloat("_RimShadeBlur",.6f);
                    for(int ch=0;ch<4;ch++)source.SetTexture(Properties[ch],masks[ch]);
                    if(mode==5) // All-white default case: test actual null defaults and generated white.
                        for(int ch=0;ch<4;ch++)source.SetTexture(Properties[ch],null);
                    candidate=NNGlobalMaskArrayBuilder.CopyTyped(source,target);
                    Texture2D whitePack=null;
                    Texture2D a=null,b=null,repeat=null,baseline=null;
                    try
                    {
                        if(mode==5)whitePack=Pack(new Texture2D[4]);
                        candidate.SetTexture("_NNPackedScalarMasks",mode==5?whitePack:packed);
                        control=new Material(source);
                        for(int ch=0;ch<4;ch++)control.SetTexture(Properties[ch],Texture2D.whiteTexture);
                        a=NNCrossShaderPreview.CaptureMaterial(source,rotation);
                        if(errors.Count!=0)throw new InvalidOperationException(errors[0]);
                        b=NNCrossShaderPreview.CaptureMaterial(candidate,rotation);
                        if(errors.Count!=0)throw new InvalidOperationException(errors[0]);
                        repeat=NNCrossShaderPreview.CaptureMaterial(candidate,rotation);
                        if(errors.Count!=0)throw new InvalidOperationException(errors[0]);
                        baseline=NNCrossShaderPreview.CaptureMaterial(control,rotation);
                        if(errors.Count!=0)throw new InvalidOperationException(errors[0]);
                        var ap=a.GetPixels();var bp=b.GetPixels();var rp=repeat.GetPixels();var cp=baseline.GetPixels();
                        float max=0,unstable=0,effect=0;int visible=0,invalid=0;
                        for(int i=0;i<ap.Length;i++)
                        {
                            if(!Valid(ap[i])||!Valid(bp[i])||!Valid(rp[i])||!Valid(cp[i])){invalid++;continue;}
                            max=Mathf.Max(max,Diff(ap[i],bp[i]));unstable=Mathf.Max(unstable,Diff(bp[i],rp[i]));
                            if(Diff(ap[i],ap[0])>.02f)visible++;
                            effect=Mathf.Max(effect,Diff(ap[i],cp[i]));
                        }
                        bool ok=invalid==0&&visible>500&&max<=.001f&&unstable<=.001f&&(mode==5?effect<=.001f:effect>.005f);
                        Debug.Log("SCALAR MASK "+(ok?"PASS":"HOLD")+" / case="+mode+" / max="+max.ToString("F6")+
                            " / repeat="+unstable.ToString("F6")+" / active effect="+effect.ToString("F6")+" / visible="+visible+" / invalid="+invalid);
                        if(!ok)throw new InvalidOperationException("Render parity or effect control failed");
                        passed++;
                    }
                    finally
                    {
                        foreach(var t in new[]{a,b,repeat,baseline,whitePack})if(t)UnityEngine.Object.DestroyImmediate(t);
                        foreach(var m in new[]{source,candidate,control})if(m)UnityEngine.Object.DestroyImmediate(m);
                        source=candidate=control=null;
                    }
                }
                Debug.Log("SCALAR MASK RENDER PASS "+passed+"/6 / desktop DX11 only / compiled binding count NOT MEASURED / GPU timing NOT MEASURED");
            }
            catch(Exception e){Debug.LogError("SCALAR MASK RENDER HOLD "+passed+"/6 / "+e.Message);}
            finally
            {
                Application.logMessageReceived-=callback;
                foreach(var m in new[]{source,candidate,control})if(m)UnityEngine.Object.DestroyImmediate(m);
                foreach(var t in masks)if(t)UnityEngine.Object.DestroyImmediate(t);
                if(packed)UnityEngine.Object.DestroyImmediate(packed);
            }
        }

        // ShaderLab legacy Int is float-backed; true Integer uses separate storage.
        internal static void SetToggle(Material material,string property,int value)
        {
            int index=material.shader.FindPropertyIndex(property);
            if(index<0)throw new InvalidOperationException("Missing toggle: "+property);
            var type=material.shader.GetPropertyType(index);
            if(type==UnityEngine.Rendering.ShaderPropertyType.Int)
            {
                material.SetInteger(property,value);
                if(material.GetInteger(property)!=value)throw new InvalidOperationException("Toggle readback mismatch: "+property);
            }
            else if(type==UnityEngine.Rendering.ShaderPropertyType.Float || type==UnityEngine.Rendering.ShaderPropertyType.Range)
            {
                material.SetFloat(property,value);
                if(material.GetFloat(property)!=value)throw new InvalidOperationException("Toggle readback mismatch: "+property);
            }
            else throw new InvalidOperationException("Unsupported toggle type: "+property+" / "+type);
        }

        private static float Diff(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        private static bool Valid(Color c)
        {
            if(float.IsNaN(c.r)||float.IsNaN(c.g)||float.IsNaN(c.b)||float.IsNaN(c.a)||
                float.IsInfinity(c.r)||float.IsInfinity(c.g)||float.IsInfinity(c.b)||float.IsInfinity(c.a))return false;
            return !(c.r>.95f&&c.g<.05f&&c.b>.95f) && !(c.r<.005f&&Mathf.Abs(c.g-1)<.005f&&Mathf.Abs(c.b-1)<.005f);
        }

        // CPU-only byte-level fixture. Does not compile, draw or switch any shader.
        [MenuItem("ねこねこツール/NN - Toon Shader/開発専用/マスク統合 データ検証")]
        private static void Test()
        {
            var input=new Texture2D[4];
            Texture2D packed=null, missing=null, mismatch=null, unexpected=null;
            try
            {
                for(int channel=0;channel<4;channel++)
                {
                    var t=new Texture2D(4,4,TextureFormat.RGBA32,true,true);
                    input[channel]=t;
                    for(int mip=0;mip<t.mipmapCount;mip++)
                    {
                        int size=Mathf.Max(1,4>>mip);var data=new Color32[size*size];
                        for(int i=0;i<data.Length;i++)data[i]=new Color32((byte)(17+channel*43+mip*7+i),222,111,19);
                        t.SetPixelData(data,mip);
                    }
                    t.Apply(false,false);
                }
                packed=Pack(input);
                int checkedBytes=0;
                for(int mip=0;mip<packed.mipmapCount;mip++)
                {
                    var result=packed.GetPixelData<Color32>(mip);
                    for(int i=0;i<result.Length;i++)
                    {
                        var p=result[i];byte[] values={p.r,p.g,p.b,p.a};
                        for(int ch=0;ch<4;ch++)
                        {
                            if(values[ch]!=input[ch].GetPixelData<Color32>(mip)[i].r)
                                throw new InvalidOperationException("Channel/mip mismatch");
                            checkedBytes++;
                        }
                    }
                }
                missing=Pack(new[]{input[0],null,input[2],null});
                foreach(var p in missing.GetPixelData<Color32>(0))
                    if(p.g!=255||p.a!=255)throw new InvalidOperationException("Missing mask must be white");
                mismatch=new Texture2D(8,8,TextureFormat.RGBA32,true,true);
                bool rejected=false;
                try{unexpected=Pack(new[]{input[0],mismatch,input[2],input[3]});}
                catch(InvalidOperationException){rejected=true;}
                if(!rejected)throw new InvalidOperationException("Mismatched resolution accepted");
                Debug.Log("NN scalar mask CPU PASS / bytes="+checkedBytes+" / missing-white PASS / mismatch rejection PASS / GPU NOT TESTED");
            }
            catch(Exception e){Debug.LogError("NN scalar mask CPU HOLD: "+e.Message);}
            finally
            {
                foreach(var t in input)if(t)UnityEngine.Object.DestroyImmediate(t);
                foreach(var t in new[]{packed,missing,mismatch,unexpected})if(t)UnityEngine.Object.DestroyImmediate(t);
            }
        }
    }
}
#endif
