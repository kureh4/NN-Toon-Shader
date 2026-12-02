#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    internal static class NNGlobalMaskArrayAssetTests
    {
        [MenuItem("ねこねこツール/NN - Toon Shader/Global Mask 配列生成検証")]
        private static void Run()
        {
            string folder=null;
            Material source=null,copy=null;Texture2DArray array=null,whiteArray=null,srgbArray=null,albedoTest=null;
            Texture2D incompatible=null,unreadable=null;
            var layers=new Texture2D[4];
            int total=0,passed=0;
            void Check(string label,bool ok)
            {
                total++;
                if(ok){passed++;Debug.Log("NN Array Asset PASS: "+label);}
                else Debug.LogError("NN Array Asset FAIL: "+label);
            }
            Texture2D Make(int slot,int size=8,bool linear=true,bool read=true)
            {
                var t=new Texture2D(size,size,TextureFormat.RGBA32,true,linear);
                for(int mip=0;mip<t.mipmapCount;mip++)
                {
                    int n=Mathf.Max(1,size>>mip);
                    var data=new Color32[n*n];
                    for(int j=0;j<data.Length;j++)data[j]=new Color32((byte)(slot*37+j),(byte)(mip*53+j),(byte)(slot*23+mip*11+j),(byte)(255-slot*31-mip*7));
                    t.SetPixelData(data,mip);
                }
                t.Apply(false,!read);return t;
            }
            bool Equal(Texture2DArray a,int slice,Texture2D t)
            {
                if(!a || !t || a.mipmapCount!=t.mipmapCount)return false;
                for(int mip=0;mip<t.mipmapCount;mip++)
                {
                    var x=a.GetPixelData<Color32>(mip,slice);var y=t.GetPixelData<Color32>(mip);
                    if(x.Length!=y.Length)return false;
                    for(int j=0;j<x.Length;j++)if(!x[j].Equals(y[j]))return false;
                }
                return true;
            }
            try
            {
                var shader=Shader.Find(NNGlobalMaskArrayBuilder.OriginalShader);
                if(!shader || !SystemInfo.supports2DArrayTextures)throw new InvalidOperationException("GPUまたはNNシェーダー非対応");
                source=new Material(shader);
                source.SetFloat("_NNGlobalMaskEnabled",1);
                source.SetFloat("_NNGlobalMaskChromaChannel",13);
                source.SetFloat("_NNGlobalMaskHueChannel",16);
                source.SetColor("_Color",new Color(.31f,.65f,.82f,.9f));
                for(int i=0;i<4;i++)
                {
                    layers[i]=Make(i);string p="_NNGlobalMask"+i;
                    source.SetTexture(p,layers[i]);source.SetTextureScale(p,new Vector2(1+i*.2f,1+i*.1f));
                    source.SetTextureOffset(p,new Vector2(i*.13f,i*.09f));
                }
                Check("compatible input",NNGlobalMaskArrayBuilder.Validate(source)==null);
                array=NNGlobalMaskArrayBuilder.BuildArray(source);
                Check("four slices / format / mips",array.depth==4 && array.graphicsFormat==layers[0].graphicsFormat && array.mipmapCount==layers[0].mipmapCount);
                Check("exact RGBA bytes for all slices and authored mips",Enumerable.Range(0,4).All(i=>Equal(array,i,layers[i])));
                copy=NNGlobalMaskArrayBuilder.BuildMaterial(source,array);
                Check("new shader and array reference",copy.shader.name==NNGlobalMaskArrayBuilder.ArrayShader && copy.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty)==array);
                Check("selectors and color preserved",copy.GetFloat("_NNGlobalMaskChromaChannel")==13 && copy.GetFloat("_NNGlobalMaskHueChannel")==16 && copy.GetColor("_Color")==source.GetColor("_Color"));
                Check("original texture references and UV transforms retained",Enumerable.Range(0,4).All(i=>{
                    string p="_NNGlobalMask"+i;
                    return copy.GetTexture(p)==layers[i] && source.GetTexture(p)==layers[i] &&
                        copy.GetTextureScale(p)==source.GetTextureScale(p) && copy.GetTextureOffset(p)==source.GetTextureOffset(p);
                }) && source.shader==shader);
                source.SetTexture("_NNGlobalMask3",null);
                whiteArray=NNGlobalMaskArrayBuilder.BuildArray(source);
                bool white=true;
                for(int mip=0;mip<whiteArray.mipmapCount;mip++)
                {
                    var pixels=whiteArray.GetPixelData<Color32>(mip,3);
                    for(int j=0;j<pixels.Length;j++)white &= pixels[j].Equals(new Color32(255,255,255,255));
                }
                Check("unassigned layer white, all mip levels",white);
                incompatible=Make(3,16);
                source.SetTexture("_NNGlobalMask3",incompatible);
                Check("different resolution rejected",NNGlobalMaskArrayBuilder.Validate(source)!=null);
                unreadable=Make(3,8,true,false);
                source.SetTexture("_NNGlobalMask3",unreadable);
                Check("non-readable input rejected",NNGlobalMaskArrayBuilder.Validate(source)!=null);
                Object.DestroyImmediate(incompatible);incompatible=Make(3,8,false);
                source.SetTexture("_NNGlobalMask3",incompatible);
                Check("mixed color space rejected",NNGlobalMaskArrayBuilder.Validate(source)!=null);
                for(int i=0;i<3;i++)source.SetTexture("_NNGlobalMask"+i,null);
                srgbArray=NNGlobalMaskArrayBuilder.BuildArray(source);
                Check("sRGB format and exact bytes retained",srgbArray.graphicsFormat==incompatible.graphicsFormat && Equal(srgbArray,3,incompatible));

                // Temporary assets test the actual persistence path. Unique folder is always cleaned up.
                string name="__NNArrayAssetTest_"+Guid.NewGuid().ToString("N");
                folder="Assets/"+name;
                string guid=AssetDatabase.CreateFolder("Assets",name);
                if(string.IsNullOrEmpty(guid))throw new InvalidOperationException("検証フォルダ作成失敗");
                for(int i=0;i<4;i++)
                {
                    AssetDatabase.CreateAsset(layers[i],folder+"/Mask"+i+".asset");
                    AssetDatabase.SaveAssetIfDirty(layers[i]);
                    source.SetTexture("_NNGlobalMask"+i,layers[i]);
                }
                AssetDatabase.CreateAsset(source,folder+"/Source.mat");AssetDatabase.SaveAssetIfDirty(source);
                string before=AssetDatabase.GetAssetDependencyHash(folder+"/Source.mat").ToString();
                var info=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Output.mat");
                var saved=AssetDatabase.LoadAssetAtPath<NNGlobalMaskArrayAsset>(folder+"/Output_Source.asset");
                Check("saved material, array and provenance",saved && saved==info && saved.IsCurrent() &&
                    saved.generatedMaterial.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty)==saved.generatedArray &&
                    Enumerable.Range(0,4).All(i=>Equal(saved.generatedArray,i,layers[i])) &&
                    AssetDatabase.GetAssetDependencyHash(folder+"/Source.mat").ToString()==before);
                Check("array inspector recognizes valid generated copy",NNGlobalMaskArrayInspector.HasUsableArray(saved.generatedMaterial) && NNGlobalMaskArrayInspector.CanEdit(saved.generatedMaterial,saved));
                var found=NNGlobalMaskArrayInspector.FindInfo(saved.generatedMaterial,out string lookupError);
                Check("inspector finds unique provenance",found==saved && lookupError==null);
                Check("normal material rejected by array inspector",!NNGlobalMaskArrayInspector.HasUsableArray(source) && !NNGlobalMaskArrayInspector.CanEdit(source,saved));
                saved.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.ArrayProperty,null);
                Check("missing array blocks editing",!NNGlobalMaskArrayInspector.CanEdit(saved.generatedMaterial,saved));
                saved.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.ArrayProperty,saved.generatedArray);
                Check("restored array enables editing",NNGlobalMaskArrayInspector.CanEdit(saved.generatedMaterial,saved));
                source.SetFloat("_NNGlobalMaskChromaChannel",14);EditorUtility.SetDirty(source);
                Check("modified source detected",!info.IsCurrent());
                Check("stale source blocks inspector editing",!NNGlobalMaskArrayInspector.CanEdit(info.generatedMaterial,info));
                AssetDatabase.SaveAssetIfDirty(source);
                var next=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Output.mat");
                Check("regeneration uses distinct output, previous copy intact",next && next!=info && next.generatedMaterial!=info.generatedMaterial &&
                    next.generatedMaterial.GetFloat("_NNGlobalMaskChromaChannel")==14 &&
                    info.generatedMaterial.GetFloat("_NNGlobalMaskChromaChannel")==13);
                var props=NNGlobalMaskArrayBuilder.AlbedoProperties;
                for(int i=0;i<4;i++)
                {
                    source.SetTexture(props[i],layers[3-i]);
                    source.SetTextureScale(props[i],new Vector2(1+i*.3f,1+i*.15f));
                    source.SetTextureOffset(props[i],new Vector2(i*.12f,i*.08f));
                    source.SetFloat("_NNPoiRGBA"+"RGBA"[i]+"TextureWeight",.2f+i*.2f);
                }
                source.SetFloat("_NNPoiRGBATextureEnabled",1);
                AssetDatabase.SaveAssetIfDirty(source);
                Check("combined input validated",NNGlobalMaskArrayBuilder.Validate(source,true)==null);
                albedoTest=NNGlobalMaskArrayBuilder.BuildAlbedoArray(source);
                Check("albedo exact bytes and all mips",Enumerable.Range(0,4).All(i=>Equal(albedoTest,i,layers[3-i])));
                var combined=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Combined.mat",true);
                Check("combined shader and both array assets",combined && combined.includesAlbedo && combined.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.CombinedShader &&
                    combined.generatedMaterial.GetTexture(NNGlobalMaskArrayBuilder.ArrayProperty)==combined.generatedArray &&
                    combined.generatedMaterial.GetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty)==combined.generatedAlbedoArray);
                Check("combined persistence and exact bytes",combined.IsCurrent() && EditorUtility.IsPersistent(combined.generatedAlbedoArray) &&
                    Enumerable.Range(0,4).All(i=>Equal(combined.generatedAlbedoArray,i,layers[3-i])));
                Check("albedo source references, ST and weights preserved",Enumerable.Range(0,4).All(i=>
                    combined.generatedMaterial.GetTexture(props[i])==source.GetTexture(props[i]) &&
                    combined.generatedMaterial.GetTextureScale(props[i])==source.GetTextureScale(props[i]) &&
                    combined.generatedMaterial.GetTextureOffset(props[i])==source.GetTextureOffset(props[i]) &&
                    combined.generatedMaterial.GetFloat("_NNPoiRGBA"+"RGBA"[i]+"TextureWeight")==source.GetFloat("_NNPoiRGBA"+"RGBA"[i]+"TextureWeight")));
                Check("combined copy recognized by inspector",NNGlobalMaskArrayInspector.CanEdit(combined.generatedMaterial,combined));
                combined.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty,null);
                Check("missing albedo array blocks edit",!NNGlobalMaskArrayInspector.CanEdit(combined.generatedMaterial,combined));
                combined.generatedMaterial.SetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty,combined.generatedAlbedoArray);
                source.SetTexture(props[0],incompatible);
                Check("mixed albedo color space rejected",NNGlobalMaskArrayBuilder.Validate(source,true)!=null);
                Check("albedo change marks combined copy stale",!combined.IsCurrent());
                Check("original shader and original mask-only copy retained",source.shader==shader && info.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.ArrayShader && !info.includesAlbedo);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                foreach(var o in new Object[]{copy,array,whiteArray,srgbArray,albedoTest,incompatible,unreadable,source})
                    if(o && !EditorUtility.IsPersistent(o))Object.DestroyImmediate(o);
                foreach(var t in layers)if(t && !EditorUtility.IsPersistent(t))Object.DestroyImmediate(t);
                if(!string.IsNullOrEmpty(folder) && AssetDatabase.IsValidFolder(folder) && !AssetDatabase.DeleteAsset(folder))
                    Debug.LogError("NN Array Asset: 検証フォルダ削除失敗 "+folder);
                Debug.Log("NN Global Mask Array asset self-test: "+passed+" / 30 PASS (executed "+total+")");
            }
        }
    }
}
#endif
