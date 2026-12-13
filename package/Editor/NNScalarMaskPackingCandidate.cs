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
            if(QualitySettings.masterTextureLimit!=0) throw new InvalidOperationException("Mipmap limit must be zero for this experiment");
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
