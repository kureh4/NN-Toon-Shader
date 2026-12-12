#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using Object = UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Editor-only provenance asset. The runtime material references the array directly.
    public sealed class NNGlobalMaskArrayAsset : ScriptableObject
    {
        public Material source;
        public Material generatedMaterial;
        public Texture2DArray generatedArray;
        public Texture2DArray generatedAlbedoArray;
        public bool includesAlbedo;
        public bool includesNormal;
        public bool stripsNormal;
        public string normalBuildTarget;
        public Texture2DArray generatedNormalArray;
        public string sourceDependencyHash;
        public string formatVersion = "1";
        public bool IsCurrent()
        {
            string p=source ? AssetDatabase.GetAssetPath(source) : "";
            return !string.IsNullOrEmpty(p) && source.shader && source.shader.name==NNGlobalMaskArrayBuilder.OriginalShader && !EditorUtility.IsDirty(source) &&
                Enumerable.Range(0,4).All(i=>{var t=source.GetTexture("_NNGlobalMask"+i);return !t || !EditorUtility.IsDirty(t);}) &&
                (!includesAlbedo || NNGlobalMaskArrayBuilder.AlbedoProperties.All(n=>{var t=source.GetTexture(n);return !t || !EditorUtility.IsDirty(t);})) &&
                generatedMaterial && generatedArray && generatedMaterial.shader &&
                generatedMaterial.shader.name==NNGlobalMaskArrayBuilder.TargetShader(includesAlbedo,includesNormal,stripsNormal) &&
                (!includesAlbedo || (generatedAlbedoArray && generatedMaterial.HasProperty(NNGlobalMaskArrayBuilder.AlbedoArrayProperty) && generatedMaterial.GetTexture(NNGlobalMaskArrayBuilder.AlbedoArrayProperty)==generatedAlbedoArray)) &&
                (!includesNormal || (normalBuildTarget==EditorUserBuildSettings.activeBuildTarget.ToString() && includesAlbedo && generatedNormalArray && generatedMaterial.HasProperty(NNGlobalMaskArrayBuilder.NormalArrayProperty) && generatedMaterial.GetTexture(NNGlobalMaskArrayBuilder.NormalArrayProperty)==generatedNormalArray && NNNormalArrayBuilder.Properties.All(n=>{var t=source.GetTexture(n);return t && !EditorUtility.IsDirty(t); }))) &&
                (!stripsNormal || (includesAlbedo && !includesNormal && NNOptimizerPlanner.StaticStateError(source)==null)) &&
                generatedMaterial.HasProperty("_NNGlobalMaskArray") &&
                generatedMaterial.GetTexture("_NNGlobalMaskArray")==generatedArray &&
                sourceDependencyHash==AssetDatabase.GetAssetDependencyHash(p).ToString();
        }
    }

    internal static class NNGlobalMaskArrayBuilder
    {
        internal const string OriginalShader="NN/NNToon Shader";
        internal const string ArrayShader="Hidden/NNToonGlobalMaskArrayPilot";
        internal const string ArrayProperty="_NNGlobalMaskArray";
        internal const string CombinedShader="Hidden/NNToonRGBAAlbedoArrayPilot";
        internal const string AlbedoArrayProperty="_NNPoiRGBAAlbedoArray";
        internal const string NormalShader="Hidden/NNToonRGBANormalArrayPilot";
        internal const string NormalArrayProperty="_NNPoiRGBANormalArray";
        internal const string PackedStripShader="Hidden/NNToonOptimizerPackedNoRGBANormal";
        internal static string TargetShader(bool albedo,bool normal,bool strip=false)=>strip?PackedStripShader:normal?NormalShader:albedo?CombinedShader:ArrayShader;
        internal static readonly string[] MaskProperties=Enumerable.Range(0,4).Select(i=>"_NNGlobalMask"+i).ToArray();
        internal static readonly string[] AlbedoProperties="RGBA".Select(c=>"_NNPoiRGBA"+c+"AlbedoTex").ToArray();
        internal static bool IsGeneratedShader(Shader s)=>s && (s.name==ArrayShader || s.name==CombinedShader || s.name=="Hidden/NNToonRGBANormalArrayPilot" || s.name=="Hidden/NNToonOptimizerNoRGBANormal" || s.name==PackedStripShader || s.name==NNOptimizerPlanner.UnusedShader);

        internal static string Validate(Material source,bool includeAlbedo=false,bool includeNormal=false,bool stripNormal=false)
        {
            if(!source || !source.shader || source.shader.name!=OriginalShader)
                return "通常OpaqueのNNマテリアルのみ対応します。";
            if(!SystemInfo.supports2DArrayTextures || !SystemInfo.SupportsTextureFormat(TextureFormat.RGBA32))
                return "Texture2DArray / RGBA32非対応です。";
            if(includeNormal && !includeAlbedo)return "法線配列にはカラー配列も必要です。";
            if(stripNormal && (!includeAlbedo || includeNormal))return "法線除外と法線配列は同時に指定できません。カラー配列が必要です。";
            if(stripNormal){var reason=NNOptimizerPlanner.StaticStateError(source);if(reason!=null)return reason;}
            var dst=Shader.Find(TargetShader(includeAlbedo,includeNormal,stripNormal));
            if(!dst || !dst.isSupported) return "配列試験用シェーダーが使用できません。";
            if(source.GetTag("RenderType",false)!="Opaque")
                return "RenderTypeがOpaque以外のマテリアルは対象外です。";
            // Do not carry keywords from one shader's local keyword space into another.
            foreach(string k in source.shaderKeywords)
                if(!dst.keywordSpace.FindKeyword(k).isValid)
                    return "未対応キーワード: "+k;
            string maskError=ValidateGroup(source,MaskProperties);
            return maskError??(includeAlbedo?ValidateGroup(source,AlbedoProperties):null)??(includeNormal?NNNormalArrayBuilder.Validate(source):null);
        }

        private static string ValidateGroup(Material source,string[] properties)
        {
            Texture2D first=null;
            foreach(string p in properties)
            {
                int id=source.shader.FindPropertyIndex(p);
                if(id<0 || source.shader.GetPropertyType(id)!=ShaderPropertyType.Texture ||
                   source.shader.GetPropertyTextureDimension(id)!=TextureDimension.Tex2D)
                    return "マスクプロパティがありません: "+p;
                var raw=source.GetTexture(p);
                if(!raw) continue; // ShaderLab default is white in all four slots.
                if(!(raw is Texture2D t)) return p+": Texture2D以外です。";
                if(!t.isReadable || t.format!=TextureFormat.RGBA32 ||
                   (t.graphicsFormat!=GraphicsFormat.R8G8B8A8_UNorm && t.graphicsFormat!=GraphicsFormat.R8G8B8A8_SRGB))
                    return p+": 読み取り可能・非圧縮RGBA32のみ対応します。元のインポート設定は自動変更しません。";
                if(t.width>SystemInfo.maxTextureSize || t.height>SystemInfo.maxTextureSize)
                    return p+": 解像度が環境の上限を超えています。";
                if(first && (t.width!=first.width || t.height!=first.height ||
                    t.graphicsFormat!=first.graphicsFormat || t.mipmapCount!=first.mipmapCount))
                    return p+": 解像度・色空間・MipMap数が一致しません。";
                if(!first) first=t;
            }
            return null;
        }

        internal static Texture2DArray BuildArray(Material source)
        {
            string error=Validate(source);
            if(error!=null) throw new InvalidOperationException(error);
            return BuildGroup(source,MaskProperties);
        }

        internal static Texture2DArray BuildAlbedoArray(Material source)
        {
            string error=Validate(source,true);
            if(error!=null)throw new InvalidOperationException(error);
            return BuildGroup(source,AlbedoProperties);
        }

        private static Texture2DArray BuildGroup(Material source,string[] properties)
        {
            var layers=properties.Select(p=>source.GetTexture(p) as Texture2D).ToArray();
            var first=layers.FirstOrDefault(t=>t);
            int width=first?first.width:1, height=first?first.height:1, mipCount=first?first.mipmapCount:1;
            bool linear=!first || !GraphicsFormatUtility.IsSRGBFormat(first.graphicsFormat);
            var array=new Texture2DArray(width,height,4,TextureFormat.RGBA32,mipCount>1,linear);
            try
            {
                if(array.mipmapCount!=mipCount || (first && array.graphicsFormat!=first.graphicsFormat))
                    throw new InvalidOperationException("配列の色空間・MipMap構造を保持できません。");
                // Both shaders sample Global Mask through sampler_MainTex.
                // Preserve the raw channel bytes, including alpha and authored mip levels.
                if(first)
                {
                    array.filterMode=first.filterMode;array.wrapModeU=first.wrapModeU;
                    array.wrapModeV=first.wrapModeV;array.anisoLevel=first.anisoLevel;array.mipMapBias=first.mipMapBias;
                }
                for(int mip=0;mip<mipCount;mip++)
                {
                    Color32[] white=null;
                    int length=Mathf.Max(1,width>>mip)*Mathf.Max(1,height>>mip);
                    for(int i=0;i<4;i++)
                    {
                        if(layers[i])
                        {
                            var data=layers[i].GetPixelData<Color32>(mip);
                            if(data.Length!=length) throw new InvalidOperationException("RGBA32データ長が一致しません。");
                            array.SetPixelData(data,mip,i);
                        }
                        else
                        {
                            if(white==null){white=new Color32[length];for(int j=0;j<length;j++)white[j]=new Color32(255,255,255,255);}
                            array.SetPixelData(white,mip,i);
                        }
                    }
                }
                array.Apply(false,false);
                return array;
            }
            catch{Object.DestroyImmediate(array);throw;}
        }

        internal static Material BuildMaterial(Material source,Texture2DArray array,Texture2DArray albedo=null,Texture2DArray normal=null,bool stripNormal=false)
        {
            bool combined=albedo!=null;
            bool normals=normal!=null;
            string error=Validate(source,combined,normals,stripNormal);
            if(error!=null) throw new InvalidOperationException(error);
            if(!array || array.depth!=4 || (combined && albedo.depth!=4) || (normals && normal.depth!=4)) throw new InvalidOperationException("4レイヤーの配列が必要です。");
            var m=CopyTyped(source,Shader.Find(TargetShader(combined,normals,stripNormal)));
            try
            {
                m.SetTexture(ArrayProperty,array);
                if(combined)m.SetTexture(AlbedoArrayProperty,albedo);
                if(normals)m.SetTexture(NormalArrayProperty,normal);
                return m;
            }
            catch{Object.DestroyImmediate(m);throw;}
        }

        internal static Material CopyTyped(Material source,Shader target)
        {
            if(!target || !target.isSupported)throw new InvalidOperationException("対象シェーダー非対応");
            foreach(string k in source.shaderKeywords)if(!target.keywordSpace.FindKeyword(k).isValid)throw new InvalidOperationException("未対応キーワード: "+k);
            var m=new Material(target);
            try
            {
                // Copy by typed property, never change the source shader or import settings.
                for(int i=0;i<source.shader.GetPropertyCount();i++)
                {
                    string p=source.shader.GetPropertyName(i);
                    int j=m.shader.FindPropertyIndex(p);
                    var kind=source.shader.GetPropertyType(i);
                    if(j<0 || m.shader.GetPropertyType(j)!=kind)
                        throw new InvalidOperationException("プロパティ互換性なし: "+p);
                    switch(kind)
                    {
                        case ShaderPropertyType.Color: m.SetColor(p,source.GetColor(p));break;
                        case ShaderPropertyType.Vector: m.SetVector(p,source.GetVector(p));break;
                        case ShaderPropertyType.Int: m.SetInteger(p,source.GetInteger(p));break;
                        case ShaderPropertyType.Range:
                        case ShaderPropertyType.Float: m.SetFloat(p,source.GetFloat(p));break;
                        case ShaderPropertyType.Texture:
                            if(m.shader.GetPropertyTextureDimension(j)!=source.shader.GetPropertyTextureDimension(i))
                                throw new InvalidOperationException("テクスチャ型が一致しません: "+p);
                            m.SetTexture(p,source.GetTexture(p));
                            m.SetTextureScale(p,source.GetTextureScale(p));
                            m.SetTextureOffset(p,source.GetTextureOffset(p));break;
                        default:throw new InvalidOperationException("未知のプロパティ型: "+p);
                    }
                }
                foreach(string k in source.shaderKeywords)
                    m.EnableKeyword(k);
                m.renderQueue=source.renderQueue;m.enableInstancing=source.enableInstancing;
                m.doubleSidedGI=source.doubleSidedGI;m.globalIlluminationFlags=source.globalIlluminationFlags;
                foreach(string pass in new[]{"FORWARD","FORWARD_ADD","SHADOW_CASTER","META"})
                    m.SetShaderPassEnabled(pass,source.GetShaderPassEnabled(pass));
                // Camera visibility must survive every typed copy, even when currently disabled.
                foreach(string p in new[]{"_NNVisibilityEnabled","_NNVisibilityNormal","_NNVisibilityMirrorVR","_NNVisibilityMirrorDesktop","_NNVisibilityCameraVR","_NNVisibilityCameraDesktop","_NNVisibilityScreenshot"})
                    if(source.HasProperty(p) && (!m.HasProperty(p) || m.GetFloat(p)!=source.GetFloat(p)))
                        throw new InvalidOperationException("表示制御の互換性なし: "+p);
                return m;
            }
            catch{Object.DestroyImmediate(m);throw;}
        }

        internal static NNGlobalMaskArrayAsset SaveCopy(Material source,string path,bool includeAlbedo=false,bool includeNormal=false,bool stripNormal=false)
        {
            string sourcePath=source ? AssetDatabase.GetAssetPath(source) : "";
            if(string.IsNullOrEmpty(sourcePath) || !EditorUtility.IsPersistent(source))
                throw new InvalidOperationException("保存済みの元マテリアルを選択してください。");
            string error=Validate(source,includeAlbedo,includeNormal,stripNormal);
            if(error!=null) throw new InvalidOperationException(error);
            if(stripNormal && NNOptimizerPlanner.ClipRisks(source,NNOptimizerPlanner.ProjectClips(),true).Count!=0)
                throw new InvalidOperationException("配列化または法線除外に関連するAnimationClipを検出しました。");
            if(EditorUtility.IsDirty(source)) throw new InvalidOperationException("元マテリアルを保存してから生成してください。");
            var packedProperties=MaskProperties.AsEnumerable();
            if(includeAlbedo)packedProperties=packedProperties.Concat(AlbedoProperties);
            if(includeNormal)packedProperties=packedProperties.Concat(NNNormalArrayBuilder.Properties);
            foreach(string property in packedProperties)
            {
                var t=source.GetTexture(property);
                if(t && (!EditorUtility.IsPersistent(t) || EditorUtility.IsDirty(t)))
                    throw new InvalidOperationException(property+": 保存済みテクスチャを指定してください。");
            }
            if(string.IsNullOrEmpty(path) || !path.StartsWith("Assets/",StringComparison.Ordinal) || !path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Assets内の.matを指定してください。");
            path=AssetDatabase.GenerateUniqueAssetPath(path);
            string stem=path.Substring(0,path.Length-4);
            string arrayPath=AssetDatabase.GenerateUniqueAssetPath(stem+"_Array.asset");
            string infoPath=AssetDatabase.GenerateUniqueAssetPath(stem+"_Source.asset");
            string albedoPath=AssetDatabase.GenerateUniqueAssetPath(stem+"_AlbedoArray.asset");
            string normalPath=AssetDatabase.GenerateUniqueAssetPath(stem+"_NormalArray.asset");
            var hash=AssetDatabase.GetAssetDependencyHash(sourcePath).ToString();
            Texture2DArray array=null,albedo=null,normal=null;Material mat=null;NNGlobalMaskArrayAsset info=null;
            bool arraySaved=false,albedoSaved=false,normalSaved=false,matSaved=false,infoSaved=false;
            try
            {
                array=BuildArray(source);
                if(includeAlbedo)albedo=BuildAlbedoArray(source);
                if(includeNormal)normal=NNNormalArrayBuilder.Build(source);
                mat=BuildMaterial(source,array,albedo,normal,stripNormal);
                info=ScriptableObject.CreateInstance<NNGlobalMaskArrayAsset>();
                array.name=source.name+"_GlobalMaskArray";mat.name=Path.GetFileNameWithoutExtension(path);
                info.source=source;info.generatedMaterial=mat;info.generatedArray=array;info.sourceDependencyHash=hash;
                info.includesAlbedo=includeAlbedo;info.generatedAlbedoArray=albedo;info.includesNormal=includeNormal;info.generatedNormalArray=normal;info.normalBuildTarget=includeNormal?EditorUserBuildSettings.activeBuildTarget.ToString():"";info.stripsNormal=stripNormal;info.formatVersion=stripNormal?"4":includeNormal?"3":includeAlbedo?"2":"1";
                AssetDatabase.CreateAsset(array,arrayPath);arraySaved=true;
                if(includeAlbedo){albedo.name=source.name+"_RGBAAlbedoArray";AssetDatabase.CreateAsset(albedo,albedoPath);albedoSaved=true;}
                if(includeNormal){normal.name=source.name+"_RGBANormalArray";AssetDatabase.CreateAsset(normal,normalPath);normalSaved=true;}
                AssetDatabase.CreateAsset(mat,path);matSaved=true;
                AssetDatabase.CreateAsset(info,infoPath);infoSaved=true;
                AssetDatabase.SaveAssetIfDirty(array);
                if(albedo)AssetDatabase.SaveAssetIfDirty(albedo);
                if(normal)AssetDatabase.SaveAssetIfDirty(normal);
                AssetDatabase.SaveAssetIfDirty(mat);
                AssetDatabase.SaveAssetIfDirty(info);
                return info;
            }
            catch
            {
                if(infoSaved)AssetDatabase.DeleteAsset(infoPath);
                if(matSaved)AssetDatabase.DeleteAsset(path);
                if(normalSaved)AssetDatabase.DeleteAsset(normalPath);
                if(albedoSaved)AssetDatabase.DeleteAsset(albedoPath);
                if(arraySaved)AssetDatabase.DeleteAsset(arrayPath);
                throw;
            }
            finally
            {
                if(info && !EditorUtility.IsPersistent(info))Object.DestroyImmediate(info);
                if(mat && !EditorUtility.IsPersistent(mat))Object.DestroyImmediate(mat);
                if(array && !EditorUtility.IsPersistent(array))Object.DestroyImmediate(array);
                if(albedo && !EditorUtility.IsPersistent(albedo))Object.DestroyImmediate(albedo);
                if(normal && !EditorUtility.IsPersistent(normal))Object.DestroyImmediate(normal);
            }
        }
    }

    internal sealed class NNGlobalMaskArrayWindow : EditorWindow
    {
        private Material source;
        private NNGlobalMaskArrayAsset info;
        private bool acknowledged;
        private bool includeAlbedo;
        private bool includeNormal;
        private bool stripNormal;
        [MenuItem("ねこねこツール/NN - Toon Shader/Global Mask 配列マテリアル生成")]
        private static void Open()
        {
            OpenFor(Selection.activeObject as Material,Selection.activeObject as NNGlobalMaskArrayAsset);
        }
        internal static void OpenFor(Material source,NNGlobalMaskArrayAsset info=null)
        {
            var w=GetWindow<NNGlobalMaskArrayWindow>("NN Global Mask Array");
            w.source=source;w.info=info;w.includeAlbedo=info && info.includesAlbedo;w.includeNormal=info && info.includesNormal;w.stripNormal=info && info.stripsNormal;w.acknowledged=false;w.Show();
        }
        private void OnGUI()
        {
            EditorGUILayout.HelpBox("試験版：通常Opaqueから別マテリアル・配列・管理データを生成。元マテリアル・画像・アバターは変更しません。未設定マスクは白。元画像の差し替え後は再生成してください。",MessageType.Info);
            EditorGUI.BeginChangeCheck();
            source=(Material)EditorGUILayout.ObjectField("元マテリアル",source,typeof(Material),false);
            if(EditorGUI.EndChangeCheck())acknowledged=false;
            EditorGUI.BeginChangeCheck();
            includeAlbedo=EditorGUILayout.ToggleLeft("RGBAカラーも配列化 (試験版)",includeAlbedo);
            if(EditorGUI.EndChangeCheck())acknowledged=false;
            if(!includeAlbedo){includeNormal=false;stripNormal=false;}
            EditorGUI.BeginChangeCheck();
            using(new EditorGUI.DisabledScope(!includeAlbedo))includeNormal=EditorGUILayout.ToggleLeft("RGBAノーマルも配列化 (試験版)",includeNormal);
            if(EditorGUI.EndChangeCheck())acknowledged=false;
            if(includeNormal)stripNormal=false;
            EditorGUI.BeginChangeCheck();
            using(new EditorGUI.DisabledScope(!includeAlbedo||includeNormal))stripNormal=EditorGUILayout.ToggleLeft("未使用RGBA法線をコンパイル時除外",stripNormal);
            if(EditorGUI.EndChangeCheck())acknowledged=false;
            if(stripNormal)EditorGUILayout.HelpBox("法線OFFの静的用途専用。保存時に関連AnimationClipを再検査します。除外後のON操作は無効です。",MessageType.Warning);
            if(includeNormal)EditorGUILayout.HelpBox("法線は現在のビルドターゲットで読み取り可能な同形式の4枚が必要です。ターゲット変更後は再生成してください。VRChatビルド未検証。",MessageType.Warning);
            string error=NNGlobalMaskArrayBuilder.Validate(source,includeAlbedo,includeNormal,stripNormal);
            if(error!=null)EditorGUILayout.HelpBox(error,MessageType.Warning);
            EditorGUILayout.HelpBox("アニメーション、MaterialPropertyBlock、外部スクリプト、独自タグの完全互換とVRChatビルドは未検証。自動差し替えはしません。",MessageType.Warning);
            acknowledged=EditorGUILayout.ToggleLeft("静的マテリアルの試験用コピーを生成する",acknowledged);
            using(new EditorGUI.DisabledScope(error!=null || !acknowledged))
            if(GUILayout.Button("別マテリアル・配列を生成"))
            {
                string p=EditorUtility.SaveFilePanelInProject("保存先",source.name+"_NNArray","mat","別のマテリアルを保存します。");
                if(!string.IsNullOrEmpty(p))
                {
                    try{info=NNGlobalMaskArrayBuilder.SaveCopy(source,p,includeAlbedo,includeNormal,stripNormal);Selection.activeObject=info.generatedMaterial;EditorGUIUtility.PingObject(info.generatedMaterial);}
                    catch(Exception e){Debug.LogException(e);EditorUtility.DisplayDialog("生成失敗",e.Message,"OK");}
                }
            }
            info=(NNGlobalMaskArrayAsset)EditorGUILayout.ObjectField("生成管理データ",info,typeof(NNGlobalMaskArrayAsset),false);
            if(info)
            {
                EditorGUILayout.ObjectField("生成マテリアル",info.generatedMaterial,typeof(Material),false);
                EditorGUILayout.ObjectField("生成配列",info.generatedArray,typeof(Texture2DArray),false);
                if(info.includesAlbedo)EditorGUILayout.ObjectField("RGBAカラー配列",info.generatedAlbedoArray,typeof(Texture2DArray),false);
                if(info.includesNormal)EditorGUILayout.ObjectField("RGBAノーマル配列",info.generatedNormalArray,typeof(Texture2DArray),false);
                EditorGUILayout.HelpBox(info.IsCurrent()?"元アセットの依存ハッシュは一致。生成物の直接編集や実行時変更は別途確認してください。":"元アセット変更または生成物の参照不一致。新しいコピーを生成してください。",info.IsCurrent()?MessageType.Info:MessageType.Warning);
                if(GUILayout.Button("元マテリアルから再生成を準備")){source=info.source;includeAlbedo=info.includesAlbedo;includeNormal=info.includesNormal;stripNormal=info.stripsNormal;acknowledged=false;}
            }
        }
    }
    internal static class NNFlipbookBuilder
    {
        // Preserve exact RGBA bytes, alpha, color space and authored mip levels.
        internal static Texture2DArray Build(Texture2D[] frames)
        {
            if(frames==null||frames.Length<1||frames.Length>128||frames.Any(t=>!t))
                throw new InvalidOperationException("1～128枚の画像が必要です。");
            if(!SystemInfo.supports2DArrayTextures||!SystemInfo.SupportsTextureFormat(TextureFormat.RGBA32))
                throw new InvalidOperationException("Texture2DArray / RGBA32非対応です。");
            var first=frames[0];
            bool linear=!GraphicsFormatUtility.IsSRGBFormat(first.graphicsFormat);
            if(frames.Any(t=>!t.isReadable||t.format!=TextureFormat.RGBA32||
                t.width!=first.width||t.height!=first.height||t.mipmapCount!=first.mipmapCount||
                t.graphicsFormat!=first.graphicsFormat))
                throw new InvalidOperationException("全画像を同じサイズ・色空間・MipMap数の読み取り可能なRGBA32にしてください。元画像は変更しません。");
            long bytes=0;
            for(int mip=0;mip<first.mipmapCount;mip++)
                bytes+=(long)Mathf.Max(1,first.width>>mip)*Mathf.Max(1,first.height>>mip)*4*frames.Length;
            if(bytes>128L*1024*1024)throw new InvalidOperationException("配列の非圧縮データが128MiBを超えます。画像サイズまたは枚数を減らしてください。");
            var array=new Texture2DArray(first.width,first.height,frames.Length,TextureFormat.RGBA32,first.mipmapCount>1,linear);
            try
            {
                if(array.graphicsFormat!=first.graphicsFormat||array.mipmapCount!=first.mipmapCount)
                    throw new InvalidOperationException("色空間・MipMapを保持できません。");
                array.filterMode=first.filterMode;array.wrapModeU=first.wrapModeU;array.wrapModeV=first.wrapModeV;
                array.anisoLevel=first.anisoLevel;array.mipMapBias=first.mipMapBias;
                for(int mip=0;mip<first.mipmapCount;mip++)
                for(int frame=0;frame<frames.Length;frame++)
                {
                    var data=frames[frame].GetPixelData<Color32>(mip);
                    if(data.Length!=Mathf.Max(1,first.width>>mip)*Mathf.Max(1,first.height>>mip))
                        throw new InvalidOperationException("RGBA32データ長不一致。");
                    array.SetPixelData(data,mip,frame);
                }
                array.Apply(false,false);
                return array;
            }
            catch{Object.DestroyImmediate(array);throw;}
        }

        [MenuItem("ねこねこツール/NN - Toon Shader/Flipbook 連番画像から配列生成")]
        private static void BuildSelected()
        {
            var frames=Selection.objects.OfType<Texture2D>().Where(t=>AssetDatabase.Contains(t))
                .OrderBy(t=>AssetDatabase.GetAssetPath(t),StringComparer.Ordinal).ThenBy(t=>t.name,StringComparer.Ordinal).ToArray();
            if(frames.Length<1){EditorUtility.DisplayDialog("Flipbook","Projectで連番画像を選択してください（ファイル名順・0001等のゼロ埋め推奨）。","OK");return;}
            if(!EditorUtility.DisplayDialog("Flipbook","ファイルパスの文字列順で "+frames.Length+" 枚を配列化します。\n最初: "+frames[0].name+"\n最後: "+frames[frames.Length-1].name+"\n元画像は変更しません。","生成","キャンセル"))return;
            string path=EditorUtility.SaveFilePanelInProject("Flipbook配列保存","NN_Flipbook","asset","新規配列を保存します。");
            if(string.IsNullOrEmpty(path))return;
            if(AssetDatabase.LoadMainAssetAtPath(path)){EditorUtility.DisplayDialog("Flipbook","既存アセットには上書きしません。","OK");return;}
            Texture2DArray array=null;
            try
            {
                array=Build(frames);
                AssetDatabase.CreateAsset(array,path);
                AssetDatabase.SaveAssets();Selection.activeObject=array;EditorGUIUtility.PingObject(array);
            }
            catch(Exception e)
            {
                if(array&&!AssetDatabase.Contains(array))Object.DestroyImmediate(array);
                Debug.LogException(e);EditorUtility.DisplayDialog("Flipbook生成失敗",e.Message,"OK");
            }
        }
    }

}
#endif
