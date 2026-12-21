#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using Object=UnityEngine.Object;
namespace NekoNeko.NNToon
{
    internal static class NNRGBAImportedValidation
    {
        static readonly string[] ColorNames="RGBA".Select(c=>"_NNPoiRGBA"+c+"AlbedoTex").ToArray();
        static readonly string[] NormalNames=NNNormalArrayBuilder.Properties;
        static bool EnvironmentOK()=>SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&GraphicsSettings.currentRenderPipeline==null&&EditorUserBuildSettings.activeBuildTarget==BuildTarget.StandaloneWindows64&&SystemInfo.supports2DArrayTextures;
        static string Validate(Texture2D[] layers,bool normal)
        {
            if(layers==null||layers.Length!=4||layers.Any(t=>!t))return "4 assigned imported Texture2D layers required";
            var first=layers[0];
            foreach(var t in layers)
            {
                var imp=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                if(!imp||EditorUtility.IsDirty(t)||EditorUtility.IsDirty(imp))return "saved clean imported texture required";
                if(normal?imp.textureType!=TextureImporterType.NormalMap:imp.textureType!=TextureImporterType.Default)return "import type mismatch";
                if(!t.isReadable||imp.streamingMipmaps||imp.crunchedCompression)return "readable, non-streaming, non-Crunch required";
                if(normal&&GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat))return "linear normal required";
                if(t.format!=TextureFormat.RGBA32&&t.format!=TextureFormat.DXT5&&(!normal||t.format!=TextureFormat.BC5))return "unsupported format "+t.format;
                if(!SystemInfo.SupportsTextureFormat(t.format)||t.width>SystemInfo.maxTextureSize||t.height>SystemInfo.maxTextureSize)return "unsupported GPU format/size";
                if(t.width!=first.width||t.height!=first.height||t.format!=first.format||t.graphicsFormat!=first.graphicsFormat||t.mipmapCount!=first.mipmapCount)return "dimensions/format/color space/mips differ";
                if(t.filterMode!=first.filterMode||t.wrapModeU!=first.wrapModeU||t.wrapModeV!=first.wrapModeV||t.anisoLevel!=first.anisoLevel||t.mipMapBias!=first.mipMapBias)return "sampling settings differ";
            }
            if(QualitySettings.globalTextureMipmapLimit!=0)return "global mipmap limit must be zero";
            return null;
        }
        static bool Exact(Texture2DArray array,Texture2D[] layers)
        {
            if(!array||array.depth!=4||array.width!=layers[0].width||array.height!=layers[0].height||array.graphicsFormat!=layers[0].graphicsFormat||array.mipmapCount!=layers[0].mipmapCount)return false;
            for(int i=0;i<4;i++)for(int mip=0;mip<array.mipmapCount;mip++)
            {
                var a=array.GetPixelData<byte>(mip,i);var b=layers[i].GetPixelData<byte>(mip);
                if(a.Length!=b.Length)return false;
                for(int k=0;k<a.Length;k++)if(a[k]!=b[k])return false;
            }
            return true;
        }
        static Texture2DArray Build(Texture2D[] layers,bool normal)
        {
            string error=Validate(layers,normal);
            if(error!=null)throw new InvalidOperationException(error);
            var first=layers[0];
            var a=new Texture2DArray(first.width,first.height,4,first.format,first.mipmapCount>1,!GraphicsFormatUtility.IsSRGBFormat(first.graphicsFormat));
            try
            {
                if(a.graphicsFormat!=first.graphicsFormat||a.mipmapCount!=first.mipmapCount)throw new InvalidOperationException("array format or mip mismatch");
                a.filterMode=first.filterMode;a.wrapModeU=first.wrapModeU;a.wrapModeV=first.wrapModeV;a.anisoLevel=first.anisoLevel;a.mipMapBias=first.mipMapBias;
                for(int i=0;i<4;i++)for(int mip=0;mip<a.mipmapCount;mip++)
                {
                    var bytes=layers[i].GetPixelData<byte>(mip);
                    if(bytes.Length!=a.GetPixelData<byte>(mip,i).Length)throw new InvalidOperationException("encoded mip length mismatch");
                    a.SetPixelData(bytes,mip,i);
                }
                a.Apply(false,false);
                if(!Exact(a,layers))throw new InvalidOperationException("encoded mip readback mismatch");
                return a;
            }
            catch{Object.DestroyImmediate(a);throw;}
        }
        static Texture2D Imported(string folder,string name,int slice,bool normal,TextureImporterFormat format,int size=32,bool readable=true)
        {
            string path=folder+"/"+name+".png";
            var png=new Texture2D(size,size,TextureFormat.RGBA32,false,true);
            try
            {
                var pixels=new Color32[size*size];
                for(int y=0;y<size;y++)for(int x=0;x<size;x++)
                {
                    if(normal)
                    {
                        float nx=Mathf.Sin(x*.35f+slice)*.5f,ny=Mathf.Cos(y*.4f+slice)*.5f;
                        pixels[y*size+x]=new Color32((byte)((nx*.5f+.5f)*255),(byte)((ny*.5f+.5f)*255),(byte)((Mathf.Sqrt(1-nx*nx-ny*ny)*.5f+.5f)*255),255);
                    }
                    else pixels[y*size+x]=new Color32((byte)(70+slice*35),(byte)(80+x*4),(byte)(210-slice*25),(byte)(180+y*2));
                }
                png.SetPixels32(pixels);png.Apply(false,false);File.WriteAllBytes(path,png.EncodeToPNG());
            }
            finally{Object.DestroyImmediate(png);}
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var imp=(TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType=normal?TextureImporterType.NormalMap:TextureImporterType.Default;
            imp.sRGBTexture=!normal;imp.isReadable=readable;imp.mipmapEnabled=true;imp.streamingMipmaps=false;imp.crunchedCompression=false;
            imp.npotScale=TextureImporterNPOTScale.None;imp.filterMode=FilterMode.Trilinear;imp.wrapMode=TextureWrapMode.Repeat;imp.anisoLevel=1;
            var settings=imp.GetPlatformTextureSettings("Standalone");settings.name="Standalone";settings.overridden=true;settings.maxTextureSize=64;settings.format=format;settings.crunchedCompression=false;imp.SetPlatformTextureSettings(settings);imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
        static Texture2DArray Persist(Texture2D[] layers,bool normal,string path)
        {
            var a=Build(layers,normal);
            try
            {
                AssetDatabase.CreateAsset(a,path);AssetDatabase.SaveAssetIfDirty(a);
                AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var saved=AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
                if(!Exact(saved,layers))throw new InvalidOperationException("persistent mip readback mismatch");
                Debug.Log("NN RGBA IMPORTED BYTES PASS / "+path+" / "+layers[0].format+" / "+layers[0].graphicsFormat+" / "+layers[0].width+"x"+layers[0].height+" / mips="+layers[0].mipmapCount);
                return saved;
            }
            finally{if(a&&!EditorUtility.IsPersistent(a))Object.DestroyImmediate(a);}
        }
        internal static void Run()
        {
            if(!EnvironmentOK()){Debug.Log("NN RGBA IMPORTED HOLD / DX11 Built-in Windows64 array support required");return;}
            if(!EditorUtility.DisplayDialog("NN RGBA imported","新規検証フォルダに画像・配列・コピーを作成します。元データは変更しません。","実行","キャンセル"))return;
            string name="NN_RGBA_ImportedValidation_"+Guid.NewGuid().ToString("N"),folder="Assets/"+name;
            int bytes=0,renders=0,negative=0;var errors=new List<string>();
            Debug.Log("NN RGBA IMPORTED / alpha.122 / direct snapshot readback");
            Texture2D mask=null;
            Application.LogCallback cb=(m,t,l)=>{if(l==LogType.Error||l==LogType.Exception||l==LogType.Assert||m.IndexOf("incompatible keyword space",StringComparison.OrdinalIgnoreCase)>=0||m.IndexOf("texture parameters",StringComparison.OrdinalIgnoreCase)>=0)errors.Add(m);};
            Application.logMessageReceived+=cb;
            try
            {
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets",name)))throw new InvalidOperationException("fixture folder failure");
                mask=new Texture2D(32,32,TextureFormat.RGBA32,false,true);
                mask.SetPixels32(Enumerable.Range(0,1024).Select(i=>new Color32((byte)(60+(i%32)*5),(byte)(80+(i/32)*4),130,110)).ToArray());mask.Apply(false,false);
                AssetDatabase.CreateAsset(mask,folder+"/Mask.asset");AssetDatabase.SaveAssetIfDirty(mask);
                var normalFormats=new[]{TextureImporterFormat.RGBA32,TextureImporterFormat.BC5,TextureImporterFormat.DXT5};
                for(int profile=0;profile<3;profile++)
                {
                    string label="P"+profile;
                    try
                    {
                        var cf=profile==0?TextureImporterFormat.RGBA32:TextureImporterFormat.DXT5;
                        var nf=normalFormats[profile];
                        var colors=Enumerable.Range(0,4).Select(i=>Imported(folder,label+"_C"+i,i,false,cf)).ToArray();
                        var normals=Enumerable.Range(0,4).Select(i=>Imported(folder,label+"_N"+i,i,true,nf)).ToArray();
                        var expectedC=profile==0?TextureFormat.RGBA32:TextureFormat.DXT5;
                        var expectedN=profile==0?TextureFormat.RGBA32:profile==1?TextureFormat.BC5:TextureFormat.DXT5;
                        if(!colors.All(t=>t&&t.format==expectedC&&GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat)&&t.mipmapCount>1)||!normals.All(t=>t&&t.format==expectedN&&!GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat)&&t.mipmapCount>1))throw new InvalidOperationException("actual import format/color space/mips mismatch");
                        var ca=Persist(colors,false,folder+"/"+label+"_Albedo.asset");bytes++;
                        var na=Persist(normals,true,folder+"/"+label+"_Normal.asset");bytes++;
                        for(int mode=0;mode<4;mode++)
                            try{if(NNRGBADualCandidate.Render(mode,colors,normals,mask,ca,na,folder+"/"+label+"_Mode"+mode+".mat",label+" "+expectedC+"/"+expectedN))renders++;}
                            catch(Exception e){Debug.Log("NN RGBA IMPORTED RENDER HOLD / "+label+"/"+mode+" / "+e.Message);}
                        if(profile==0)
                        {
                            void Check(string what,Texture2D[] layers,bool normal)
                            {
                                bool ok=Validate(layers,normal)!=null;if(ok)negative++;
                                Debug.Log("NN RGBA IMPORTED NEGATIVE "+(ok?"PASS":"HOLD")+" / "+what);
                            }
                            var missing=(Texture2D[])normals.Clone();missing[0]=null;Check("missing normal",missing,true);
                            var wrong=(Texture2D[])normals.Clone();wrong[0]=colors[0];Check("wrong import type",wrong,true);
                            var small=(Texture2D[])colors.Clone();small[0]=Imported(folder,"Small",0,false,cf,16);Check("different dimensions",small,false);
                            var unreadable=(Texture2D[])colors.Clone();unreadable[0]=Imported(folder,"Unreadable",0,false,cf,32,false);Check("non-readable",unreadable,false);
                        }
                    }
                    catch(Exception e){Debug.Log("NN RGBA IMPORTED PROFILE HOLD / "+label+" / "+e);}
                }
            }
            catch(Exception e){Debug.Log("NN RGBA IMPORTED HOLD / "+e);}
            finally
            {
                Application.logMessageReceived-=cb;
                if(mask&&!EditorUtility.IsPersistent(mask))Object.DestroyImmediate(mask);
                Debug.Log("NN RGBA IMPORTED COMPLETE "+(bytes==6&&renders==12&&negative==4&&errors.Count==0?"PASS":"HOLD")+" / arrays="+bytes+"/6 / saved-render="+renders+"/12 / negative="+negative+"/4 / errors="+errors.Count+" / "+folder+" / fixture assets retained; no original edits");
                foreach(var e in errors.Distinct().Take(10))Debug.Log("NN RGBA IMPORTED OBSERVED ERROR / "+e);
            }
        }
        static Texture2D[] Layers(Material m,string[] names)=>names.Select(n=>m.HasProperty(n)?m.GetTexture(n) as Texture2D:null).ToArray();
        internal static void Audit()
        {
            var root=Selection.activeGameObject;if(!root)return;
            if(!EnvironmentOK()){Debug.Log("NN RGBA AVATAR HOLD / DX11 Built-in Windows64 array support required");return;}
            var rs=root.GetComponentsInChildren<Renderer>(true);
            var mats=rs.SelectMany(r=>r.sharedMaterials).Where(m=>m).Distinct().ToArray();
            var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true).Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
            var packed=ColorNames.Concat(NormalNames).ToArray();
            int eligible=0,held=0,unsupported=0;
            foreach(var m in mats)
            {
                if(!NNRGBADualCandidate.Sources.Contains(m.shader.name)){unsupported++;Debug.Log("NN RGBA AVATAR OUTSIDE / "+m.name+" / "+m.shader.name);continue;}
                var reasons=new List<string>();
                if(!EditorUtility.IsPersistent(m)||EditorUtility.IsDirty(m))reasons.Add("source not saved/clean");
                if(rs.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock()))reasons.Add("property block");
                foreach(string p in new[]{"_NNPoiRGBAEnabled","_NNPoiRGBATextureEnabled","_NNPoiRGBANormalEnabled"})
                    if(!m.HasProperty(p)||m.GetFloat(p)<=.5f)reasons.Add(p+" not active; unused-feature optimizer preferred");
                var colors=Layers(m,ColorNames);var normals=Layers(m,NormalNames);
                var ec=Validate(colors,false);var en=Validate(normals,true);if(ec!=null)reasons.Add("albedo: "+ec);if(en!=null)reasons.Add("normal: "+en);
                foreach(var clip in clips)
                {
                    bool Relevant(EditorCurveBinding b)=>packed.Any(n=>(b.propertyName??"").IndexOf(n,StringComparison.Ordinal)>=0);
                    if(AnimationUtility.GetCurveBindings(clip).Any(Relevant)||AnimationUtility.GetObjectReferenceCurveBindings(clip).Any(b=>Relevant(b)||AnimationUtility.GetObjectReferenceCurve(clip,b).Any(k=>k.value==m)))reasons.Add("animation: "+clip.name);
                }
                if(reasons.Count>0){held++;Debug.Log("NN RGBA AVATAR HOLD / "+m.name+" / "+string.Join(" | ",reasons.Distinct().Take(12)));}
                else{eligible++;Debug.Log("NN RGBA AVATAR CANDIDATE / "+m.name+" / "+colors[0].format+" / "+normals[0].format+" / static data preflight only");}
            }
            Debug.Log("NN RGBA AVATAR AUDIT / alpha.122 / materials="+mats.Length+" / clips="+clips.Length+" / candidates="+eligible+" / held="+held+" / outside="+unsupported+" / no originals edited, no actual avatar rendering or runtime/build-generated animation certification");
        }
    }
}
#endif
