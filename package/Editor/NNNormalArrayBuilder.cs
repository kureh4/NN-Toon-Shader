#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Experimental.Rendering;
using Object=UnityEngine.Object;

namespace NekoNeko.NNToon
{
    // Copy the actual imported encoded mip bytes, not decoded/re-encoded RGB.
    // This preserves Unity's normal-map channel packing for the same platform.
    internal static class NNNormalArrayBuilder
    {
        internal static readonly string[] Properties="RGBA".Select(c=>"_NNPoiRGBA"+c+"NormalMap").ToArray();

        internal static string Validate(Material source)
        {
            Texture2D first=null;
            int assigned=0;
            foreach(string p in Properties)
            {
                int id=source.shader.FindPropertyIndex(p);
                if(id<0 || source.shader.GetPropertyType(id)!=ShaderPropertyType.Texture ||
                    source.shader.GetPropertyTextureDimension(id)!=TextureDimension.Tex2D)
                    return p+": 法線プロパティなし";
                var raw=source.GetTexture(p);
                if(!raw)continue;
                if(!(raw is Texture2D t))return p+": Texture2D以外";
                var importer=AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                if(importer!=null && importer.textureType!=TextureImporterType.NormalMap)
                    return p+": Normal mapとしてインポートしてください。";
                if(!t.isReadable)return p+": Read/Write Enabledが必要です（自動変更しません）。";
                if(GraphicsFormatUtility.IsSRGBFormat(t.graphicsFormat))
                    return p+": Linear法線のみ対応";
                if(t.format!=TextureFormat.RGBA32 && t.format!=TextureFormat.BC5 && t.format!=TextureFormat.DXT5)
                    return p+": 対応形式はRGBA32 / BC5 / DXT5（非Crunch）です。";
                if(!SystemInfo.SupportsTextureFormat(t.format))return p+": GPU非対応形式";
                if(t.width>SystemInfo.maxTextureSize || t.height>SystemInfo.maxTextureSize)
                    return p+": 解像度上限超過";
                if(first && (t.width!=first.width || t.height!=first.height || t.format!=first.format ||
                    t.graphicsFormat!=first.graphicsFormat || t.mipmapCount!=first.mipmapCount))
                    return p+": 法線の解像度・圧縮形式・MipMap数が一致しません。";
                if(!first)first=t;
                assigned++;
            }
            // Never invent a compressed neutral normal or recompress authored data.
            // Also reject missing slots for uncompressed imported maps: encoding of
            // the original shader's built-in bump texture must not be assumed.
            if(assigned!=4)return "法線配列には4枚の互換テクスチャが必要です。未設定スロットの自動補完は未対応です。";
            return null;
        }

        internal static Texture2DArray Build(Material source)
        {
            string error=Validate(source);
            if(error!=null)throw new InvalidOperationException(error);
            var layers=Properties.Select(p=>(Texture2D)source.GetTexture(p)).ToArray();
            var first=layers[0];
            var array=new Texture2DArray(first.width,first.height,4,first.format,first.mipmapCount>1,true);
            try
            {
                if(array.graphicsFormat!=first.graphicsFormat || array.mipmapCount!=first.mipmapCount)
                    throw new InvalidOperationException("法線配列の形式・MipMapを保持できません。");
                array.filterMode=first.filterMode;array.wrapModeU=first.wrapModeU;
                array.wrapModeV=first.wrapModeV;array.anisoLevel=first.anisoLevel;array.mipMapBias=first.mipMapBias;
                for(int mip=0;mip<first.mipmapCount;mip++)
                for(int slice=0;slice<4;slice++)
                {
                    var bytes=layers[slice].GetPixelData<byte>(mip);
                    if(bytes.Length!=array.GetPixelData<byte>(mip,slice).Length)
                        throw new InvalidOperationException("圧縮ブロックのバイト長が一致しません。");
                    array.SetPixelData(bytes,mip,slice);
                }
                array.Apply(false,false);
                return array;
            }
            catch{Object.DestroyImmediate(array);throw;}
        }
    }
}
#endif
