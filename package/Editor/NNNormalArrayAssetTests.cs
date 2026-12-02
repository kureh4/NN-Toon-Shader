#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    internal static class NNNormalArrayAssetTests
    {
        [MenuItem("ねこねこツール/NN - Toon Shader/RGBA ノーマル配列生成検証")]
        private static void Run()
        {
            string folder=null;
            Material source=null;
            Texture2D png=null;
            Texture2DArray array=null;
            int passed=0,total=0;
            const int expected=24;
            void Check(string label,bool ok)
            {
                total++;
                if(ok){passed++;Debug.Log("NN Normal Asset PASS: "+label);}
                else Debug.LogError("NN Normal Asset FAIL: "+label);
            }
            bool Equal(Texture2DArray a,int slice,Texture2D t)
            {
                if(!a || !t || a.graphicsFormat!=t.graphicsFormat || a.mipmapCount!=t.mipmapCount)return false;
                for(int mip=0;mip<t.mipmapCount;mip++)
                {
                    var x=a.GetPixelData<byte>(mip,slice);
                    var y=t.GetPixelData<byte>(mip);
                    if(x.Length!=y.Length)return false;
                    for(int j=0;j<x.Length;j++)if(x[j]!=y[j])return false;
                }
                return true;
            }
            try
            {
                if(EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows64 &&
                   EditorUserBuildSettings.activeBuildTarget!=BuildTarget.StandaloneWindows)
                    throw new InvalidOperationException("Windows Standaloneターゲットで実行してください。");
                var shader=Shader.Find(NNGlobalMaskArrayBuilder.OriginalShader);
                if(!shader)throw new InvalidOperationException("通常NNシェーダーなし");
                source=new Material(shader);
                string name="__NNNormalArrayTest_"+Guid.NewGuid().ToString("N");
                folder="Assets/"+name;
                if(string.IsNullOrEmpty(AssetDatabase.CreateFolder("Assets",name)))
                    throw new InvalidOperationException("検証フォルダ作成失敗");
                AssetDatabase.CreateAsset(source,folder+"/Source.mat");
                var paths=new string[4];
                for(int i=0;i<4;i++)
                {
                    png=new Texture2D(16,16,TextureFormat.RGBA32,false,true);
                    var pixels=new Color32[256];
                    for(int y=0;y<16;y++)for(int x=0;x<16;x++)
                    {
                        float nx=Mathf.Sin(x*.35f+i)*.5f,ny=Mathf.Cos(y*.4f+i)*.5f;
                        pixels[y*16+x]=new Color32((byte)((nx*.5f+.5f)*255),(byte)((ny*.5f+.5f)*255),(byte)((Mathf.Sqrt(1-nx*nx-ny*ny)*.5f+.5f)*255),255);
                    }
                    png.SetPixels32(pixels);png.Apply(false,false);
                    paths[i]=folder+"/Normal"+i+".png";
                    File.WriteAllBytes(paths[i],png.EncodeToPNG());
                    Object.DestroyImmediate(png);png=null;
                    AssetDatabase.ImportAsset(paths[i],ImportAssetOptions.ForceSynchronousImport);
                }
                void ImportFormat(TextureImporterFormat format)
                {
                    for(int i=0;i<4;i++)
                    {
                        var imp=(TextureImporter)AssetImporter.GetAtPath(paths[i]);
                        imp.textureType=TextureImporterType.NormalMap;
                        imp.sRGBTexture=false;imp.isReadable=true;
                        imp.mipmapEnabled=true;imp.streamingMipmaps=false;
                        imp.crunchedCompression=false;
                        var settings=imp.GetPlatformTextureSettings("Standalone");
                        settings.name="Standalone";settings.overridden=true;
                        settings.maxTextureSize=32;settings.format=format;
                        settings.crunchedCompression=false;
                        imp.SetPlatformTextureSettings(settings);imp.SaveAndReimport();
                        source.SetTexture(NNNormalArrayBuilder.Properties[i],AssetDatabase.LoadAssetAtPath<Texture2D>(paths[i]));
                        source.SetFloat("_NNPoiRGBA"+"RGBA"[i]+"NormalStrength",.35f+i*.2f);
                    }
                    source.SetFloat("_NNPoiRGBAEnabled",1);source.SetFloat("_NNPoiRGBANormalEnabled",1);
                    EditorUtility.SetDirty(source);AssetDatabase.SaveAssetIfDirty(source);
                }
                foreach(var f in new[]{TextureImporterFormat.RGBA32,TextureImporterFormat.BC5,TextureImporterFormat.DXT5})
                {
                    ImportFormat(f);
                    var layers=NNNormalArrayBuilder.Properties.Select(p=>source.GetTexture(p) as Texture2D).ToArray();
                    var target=f==TextureImporterFormat.BC5?TextureFormat.BC5:f==TextureImporterFormat.DXT5?TextureFormat.DXT5:TextureFormat.RGBA32;
                    Check(f+" actual imported format",layers.All(t=>t && t.format==target && t.isReadable));
                    Check(f+" valid input",NNGlobalMaskArrayBuilder.Validate(source,true,true)==null);
                    array=NNNormalArrayBuilder.Build(source);
                    Check(f+" exact imported mip bytes",Enumerable.Range(0,4).All(i=>Equal(array,i,layers[i])));
                    Object.DestroyImmediate(array);array=null;
                    var info=NNGlobalMaskArrayBuilder.SaveCopy(source,folder+"/Output_"+f+".mat",true,true);
                    Check(f+" persisted array bytes and provenance",info && info.IsCurrent() && info.includesNormal &&
                        info.generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.NormalShader &&
                        EditorUtility.IsPersistent(info.generatedNormalArray) &&
                        Enumerable.Range(0,4).All(i=>Equal(info.generatedNormalArray,i,layers[i])));
                    Check(f+" all three arrays and strengths",NNGlobalMaskArrayInspector.CanEdit(info.generatedMaterial,info) &&
                        Enumerable.Range(0,4).All(i=>info.generatedMaterial.GetFloat("_NNPoiRGBA"+"RGBA"[i]+"NormalStrength")==source.GetFloat("_NNPoiRGBA"+"RGBA"[i]+"NormalStrength")));
                    global::NNToon.NNShaderValidationWindow.CompareImportedNormalArray(source,info.generatedMaterial,out bool parity,out bool effect,out string detail);
                    Check(f+" imported normal draw parity "+detail,parity);
                    Check(f+" imported normal effect observed "+detail,effect);
                }
                var last=source.GetTexture(NNNormalArrayBuilder.Properties[3]);
                source.SetTexture(NNNormalArrayBuilder.Properties[3],null);
                Check("missing normal rejected",NNGlobalMaskArrayBuilder.Validate(source,true,true)!=null);
                source.SetTexture(NNNormalArrayBuilder.Properties[3],last);
                Check("normal without albedo rejected",NNGlobalMaskArrayBuilder.Validate(source,false,true)!=null);
                var importer=(TextureImporter)AssetImporter.GetAtPath(paths[0]);
                importer.isReadable=false;importer.SaveAndReimport();
                source.SetTexture(NNNormalArrayBuilder.Properties[0],AssetDatabase.LoadAssetAtPath<Texture2D>(paths[0]));
                Check("non-readable imported normal rejected",NNGlobalMaskArrayBuilder.Validate(source,true,true)!=null);
            }
            catch(Exception e){Debug.LogException(e);}
            finally
            {
                if(png)Object.DestroyImmediate(png);
                if(array)Object.DestroyImmediate(array);
                if(source && !EditorUtility.IsPersistent(source))Object.DestroyImmediate(source);
                if(!string.IsNullOrEmpty(folder) && AssetDatabase.IsValidFolder(folder) && !AssetDatabase.DeleteAsset(folder))
                    Debug.LogError("NN Normal Asset: 検証フォルダ削除失敗 "+folder);
                Debug.Log("NN Normal Array asset self-test: "+passed+" / "+expected+" PASS (executed "+total+"; VRChat build pending)");
            }
        }
    }
}
#endif
