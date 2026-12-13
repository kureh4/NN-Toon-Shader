#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace NekoNeko.NNToon
{
    // Read-only research. Never changes renderer/material references or import settings.
    internal static class NNResourceOpportunityAudit
    {
        const string Menu="ねこねこツール/NN - Toon Shader/開発専用/未使用機能・重複参照調査";
        const string Opaque="Hidden/NNToon_ltspass_opaque";
        const string Transparent="Hidden/NNToon_ltspass_transparent";
        static readonly string[] Switches=new[]{"_UseShadow","_UseMain2ndTex","_UseMain3rdTex","_UseRimShade","_UseEmission","_UseEmission2nd",
            "_UseMatCap","_UseMatCap2nd","_UseRim","_UseBacklight","_UseReflection","_UseBumpMap","_UseBump2ndMap","_UseAnisotropy",
            "_UseParallax","_UseGlitter","_UseAudioLink","_NNPoiRGBANormalEnabled"}.Concat(NNOptimizerPlanner.ProfileSwitches).Distinct().ToArray();
        sealed class PassEvidence
        {
            public string Name, Error;
            public HashSet<string> Bindings;
        }
        static string[] Passes(string name,out string source)
        {
            source=null;
            switch(name)
            {
                case "NN/NNToon Shader": source=Opaque;return new[]{"FORWARD","FORWARD_ADD"};
                case "Hidden/NNToonOutline":source=Opaque;return new[]{"FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"};
                case "Hidden/NNToonTransparent":source=Transparent;return new[]{"FORWARD","FORWARD_ADD"};
                case "Hidden/NNToonTwoPassTransparentOutline":source=Transparent;return new[]{"FORWARD_BACK","FORWARD","FORWARD_OUTLINE","FORWARD_ADD","FORWARD_ADD_OUTLINE"};
                case "Hidden/NNToonOptimizerUnusedProfile":source="Hidden/NNToon_ltspass_opaque_opt_unused";return new[]{"FORWARD","FORWARD_ADD"};
                case "Hidden/NNToonOptimizerNoRGBANormal":source="Hidden/NNToon_ltspass_opaque_opt_no_rgba_normal";return new[]{"FORWARD","FORWARD_ADD"};
                default:return Array.Empty<string>();
            }
        }
        static PassEvidence Inspect(string shaderName,string passName)
        {
            var result=new PassEvidence{Name=passName};
            try
            {
                var shader=Shader.Find(shaderName);
                if(!shader||!shader.isSupported)throw new InvalidOperationException("pass shader unavailable");
                var data=ShaderUtil.GetShaderData(shader);
                var sub=data.GetSubshader(0);
                for(int i=0;i<sub.PassCount;i++)
                {
                    var pass=sub.GetPass(i);
                    if(!string.Equals(pass.Name,passName,StringComparison.OrdinalIgnoreCase))continue;
                    var info=pass.CompileVariant(UnityEditor.Rendering.ShaderType.Fragment,new[]{"DIRECTIONAL"},
                        UnityEditor.Rendering.ShaderCompilerPlatform.D3D,BuildTarget.StandaloneWindows64,Graphics.activeTier);
                    if(!info.Success||info.ShaderData==null||info.ShaderData.Length==0||info.TextureBindings==null)
                        throw new InvalidOperationException("fragment compilation failed");
                    result.Bindings=new HashSet<string>(info.TextureBindings.Select(t=>t.Name));
                    Debug.Log("NN RESOURCE PASS / "+shaderName+" / "+passName+" / DIRECTIONAL / "+Graphics.activeTier+
                        " / texture slots="+info.TextureBindings.Select(t=>t.Index).Distinct().Count()+" / names="+string.Join(", ",result.Bindings.OrderBy(n=>n)));
                    return result;
                }
                throw new InvalidOperationException("pass missing");
            }
            catch(Exception e){result.Error=e.Message;Debug.LogWarning("NN RESOURCE PASS HOLD / "+shaderName+" / "+passName+" / "+e.Message);return result;}
        }
        static bool NumericOff(Material m,string p)
        {
            int index=m.shader.FindPropertyIndex(p);
            if(index<0)return false;
            var type=m.shader.GetPropertyType(index);
            if(type==ShaderPropertyType.Int)return m.GetInteger(p)==0;
            return (type==ShaderPropertyType.Float||type==ShaderPropertyType.Range)&&m.GetFloat(p)==0;
        }
        static string Identity(Texture t)
        {
            if(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(t,out string guid,out long fileId))
                return guid+":"+fileId;
            return "session:"+t.GetInstanceID();
        }
        static bool Touches(string curve,string prop)
        {
            return curve==prop||curve.EndsWith("."+prop,StringComparison.Ordinal)||
                curve.IndexOf(prop+".",StringComparison.Ordinal)>=0||curve.IndexOf(prop+"_ST",StringComparison.Ordinal)>=0;
        }
        static string PassUsage(string p,PassEvidence[] evidence)
        {
            var present=evidence.Where(e=>e.Bindings!=null&&e.Bindings.Contains(p)).Select(e=>e.Name).ToArray();
            if(present.Length>0)return string.Join("+",present);
            return evidence.Length==0||evidence.Any(e=>e.Bindings==null)?"unknown":"not bound in tested fragments";
        }

        [MenuItem(Menu)]
        static void Audit()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("NN RESOURCE AUDIT HOLD / Edit Mode required");return;}
            var root=Selection.activeGameObject;
            if(!root){Debug.LogWarning("NN RESOURCE AUDIT HOLD / select avatar root");return;}
            try
            {
                var renderers=root.GetComponentsInChildren<Renderer>(true);
                var mats=renderers.SelectMany(r=>r.sharedMaterials).Where(m=>m&&m.shader).Distinct().ToArray();
                var clips=NNOptimizerPlanner.ProjectClips().Concat(root.GetComponentsInChildren<Animator>(true)
                    .Where(a=>a.runtimeAnimatorController).SelectMany(a=>a.runtimeAnimatorController.animationClips)).Where(c=>c).Distinct().ToArray();
                var animated=new HashSet<string>();
                int swap=0;
                foreach(var clip in clips)
                {
                    foreach(var b in AnimationUtility.GetCurveBindings(clip).Concat(AnimationUtility.GetObjectReferenceCurveBindings(clip)))
                    {
                        string p=b.propertyName??"";
                        if(p.IndexOf("material",StringComparison.OrdinalIgnoreCase)>=0||typeof(Renderer).IsAssignableFrom(b.type))
                        {
                            animated.Add(p);
                            if(p.IndexOf("m_Materials",StringComparison.OrdinalIgnoreCase)>=0)swap++;
                        }
                    }
                }
                bool dx11=GraphicsSettings.currentRenderPipeline==null&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11;
                var cache=new Dictionary<string,PassEvidence>();
                int groups=0,aliasGroups=0,coBoundGroups=0,unusedCandidates=0,normalCandidates=0,alreadyOptimized=0;
                int declared=0,assigned=0,defaultMasks=0;
                Debug.Log("NN RESOURCE AUDIT START / root="+root.name+" / mats="+mats.Length+" / clips="+clips.Length+" / DX11="+dx11+" / READ ONLY");
                foreach(var m in mats.OrderBy(x=>x.name))
                {
                    var passNames=Passes(m.shader.name,out string source);
                    var evidence=new List<PassEvidence>();
                    if(dx11)foreach(string pass in passNames)
                    {
                        string key=source+"/"+pass;
                        if(!cache.TryGetValue(key,out var item)){item=Inspect(source,pass);cache.Add(key,item);}
                        evidence.Add(item);
                    }
                    var ev=evidence.ToArray();
                    var props=Enumerable.Range(0,m.shader.GetPropertyCount()).Where(i=>m.shader.GetPropertyType(i)==ShaderPropertyType.Texture)
                        .Select(i=>m.shader.GetPropertyName(i)).ToArray();
                    var set=props.Where(p=>m.GetTexture(p)).ToArray();
                    declared+=props.Length;assigned+=set.Length;
                    var off=Switches.Where(p=>NumericOff(m,p)).ToArray();
                    var offRisks=off.Where(p=>animated.Any(a=>Touches(a,p))).ToArray();
                    var missingMasks=NNScalarMaskPackingCandidate.Properties.Where(p=>props.Contains(p)&&!m.GetTexture(p)).ToArray();
                    defaultMasks+=missingMasks.Length;
                    bool block=renderers.Any(r=>r.sharedMaterials.Contains(m)&&r.HasPropertyBlock());
                    Debug.Log("NN RESOURCE MATERIAL / "+m.name+" / shader="+m.shader.name+" / assigned="+set.Length+"/"+props.Length+
                        " / off="+string.Join(",",off)+" / possibly animated OFF="+string.Join(",",offRisks)+" / property block="+block+
                        " / unassigned scalar masks="+missingMasks.Length+"/4 / tested passes="+ev.Count(e=>e.Bindings!=null)+"/"+passNames.Length+
                        " / material keywords="+string.Join(",",m.shaderKeywords),m);
                    if(m.shader.name==NNGlobalMaskArrayBuilder.OriginalShader)
                    {
                        string a=NNOptimizerPlanner.StaticStateError(m,true),b=NNOptimizerPlanner.StaticStateError(m,false);
                        var ra=NNOptimizerPlanner.ClipRisks(m,clips,false,true);var rb=NNOptimizerPlanner.ClipRisks(m,clips,false,false);
                        bool clear=!block&&swap==0;
                        if(a==null&&ra.Count==0&&clear)unusedCandidates++;
                        else if(b==null&&rb.Count==0&&clear)normalCandidates++;
                        Debug.Log("NN RESOURCE OPTIMIZER / "+m.name+" / unused="+(a??"static OK")+" / risks="+ra.Count+
                            " / normal="+(b??"static OK")+" / risks="+rb.Count+" / extra guard="+clear+" / static only",m);
                    }
                    else if(m.shader.name==NNOptimizerPlanner.UnusedShader||m.shader.name==NNOptimizerPlanner.StaticShader)
                    {alreadyOptimized++;Debug.Log("NN RESOURCE OPTIMIZER / "+m.name+" / already optimized profile; no additional stripping assumed",m);}
                    else Debug.Log("NN RESOURCE OPTIMIZER / "+m.name+" / existing planner does not support this shader profile",m);
                    foreach(var g in set.GroupBy(p=>m.GetTexture(p)).Where(g=>g.Count()>1))
                    {
                        groups++;
                        var names=g.OrderBy(p=>p).ToArray();
                        bool sameST=names.All(p=>m.GetTextureScale(p)==m.GetTextureScale(names[0])&&m.GetTextureOffset(p)==m.GetTextureOffset(names[0]));
                        var coBound=ev.Where(e=>e.Bindings!=null&&names.Count(p=>e.Bindings.Contains(p))>=2).Select(e=>e.Name).ToArray();
                        bool complete=ev.Length==passNames.Length&&ev.Length>0&&ev.All(e=>e.Bindings!=null);
                        bool alias=complete&&names.Any(p=>!ev.Any(e=>e.Bindings.Contains(p)));
                        if(alias)aliasGroups++;
                        if(coBound.Length>0)coBoundGroups++;
                        var risk=names.Where(p=>animated.Any(a=>Touches(a,p))).ToArray();
                        Debug.Log("NN RESOURCE DUPLICATE / "+m.name+" / texture="+g.Key.name+" / id="+Identity(g.Key)+
                            " / sameST="+sameST+" / possibly animated="+string.Join(",",risk)+" / co-bound passes="+string.Join(",",coBound)+
                            " / usage="+string.Join(" | ",names.Select(p=>p+"="+PassUsage(p,ev)))+
                            " / same texture object confirmed; sampling equivalence NOT proven",m);
                    }
                }
                Debug.Log("NN RESOURCE AUDIT COMPLETE / mats="+mats.Length+" / assigned="+assigned+"/"+declared+
                    " / unassigned scalar masks="+defaultMasks+" / same-object groups="+groups+" / groups with unbound property="+aliasGroups+
                    " / groups co-bound in selected pass="+coBoundGroups+" / optimizer unused candidate="+unusedCandidates+
                    " / normal candidate="+normalCandidates+" / already optimized="+alreadyOptimized+" / project material swap bindings="+swap+
                    " / unique compiled pass tests="+cache.Count+" / successful="+cache.Values.Count(x=>x.Bindings!=null)+
                    " / READ ONLY / selected directional fragment variants, not all passes / no GPU or VRAM savings inferred");
            }
            catch(Exception e){Debug.LogError("NN RESOURCE AUDIT HOLD / "+e);}
        }
    }
}
#endif
