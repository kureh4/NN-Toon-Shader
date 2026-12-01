from pathlib import Path
import json, re, subprocess, sys
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
old='0.1.3-alpha.1'
new='0.1.4-alpha.1'
def read(p): return p.read_text(encoding='utf-8')
def put(p,s): p.write_text(s,encoding='utf-8')
def replace(s,a,b,n=1):
    assert s.count(a)==n, (a[:100],s.count(a),n)
    return s.replace(a,b)
m=json.loads(read(pkg/'package.json'))
assert m['version']==old
shader=pkg/'Shaders/NNToon.shader'
s=read(shader)
props='''        _MainTexHSVG ("HSV / Gamma", Vector) = (0, 1, 1, 1)
        [NoScaleOffset] _MainColorAdjustMask ("Color Adjust Mask", 2D) = "white" {}
        [NoScaleOffset] _NNLilGradationTex ("lilToon Gradation Map", 2D) = "white" {}
        _NNLilGradationStrength ("lilToon Gradation Strength", Range(0,1)) = 0
'''
s=replace(s,'\t\t[HideInInspector] _NNLilLighting',props+'\t\t[HideInInspector] _NNLilLighting')
# The tone correction formula below is from lilToon 2.4.1
# lil_common_functions.hlsl, with the original MIT license in LICENSES.
hlsl='''        // lilToon 2.4.1 tone correction, Copyright (c) lilxyzw, MIT.
        // Adapted sampling and symbol names; original HSVG formula preserved.
        float4 _MainTexHSVG;
        float _NNLilGradationStrength;
        Texture2D _MainColorAdjustMask;
        Texture2D _NNLilGradationTex;
        float3 NNLilToneCorrection(float3 c, float4 hsvg)
        {
            c = pow(abs(c), hsvg.w);
            float4 p = (c.b > c.g) ? float4(c.bg,-1.0,2.0/3.0) : float4(c.gb,0.0,-1.0/3.0);
            float4 q = (p.x > c.r) ? float4(p.xyw, c.r) : float4(c.r, p.yzx);
            float d = q.x - min(q.w, q.y);
            float e = 1.0e-10;
            float3 hsv = float3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
            hsv = float3(hsv.x+hsvg.x,saturate(hsv.y*hsvg.y),saturate(hsv.z*hsvg.z));
            return hsv.z - hsv.z * hsv.y + hsv.z * hsv.y * saturate(abs(frac(hsv.x + float3(1.0, 2.0/3.0, 1.0/3.0)) * 6.0 - 3.0) - 1.0);
        }
        float3 NNLilApplyMainTone(float3 col, float2 uv, SamplerState mainSampler)
        {
            // Neutral properties preserve original Poi rendering including HDR.
            bool tone = any(_MainTexHSVG != float4(0,1,1,1));
            if (!tone && _NNLilGradationStrength == 0.0) return col;
            float3 corrected = tone ? NNLilToneCorrection(col, _MainTexHSVG) : col;
            if (_NNLilGradationStrength != 0.0)
            {
                float3 coord = corrected;
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    coord = saturate(1.055 * pow(abs(coord), 0.416666667) - 0.055);
                #endif
                float3 mapped = float3(
                    _NNLilGradationTex.Sample(sampler_linear_clamp, float2(coord.r,0.5)).r,
                    _NNLilGradationTex.Sample(sampler_linear_clamp, float2(coord.g,0.5)).g,
                    _NNLilGradationTex.Sample(sampler_linear_clamp, float2(coord.b,0.5)).b);
                #if !defined(UNITY_COLORSPACE_GAMMA)
                    coord = coord * (coord * (coord * 0.305306011 + 0.682171111) + 0.012522878);
                    mapped = mapped * (mapped * (mapped * 0.305306011 + 0.682171111) + 0.012522878);
                #endif
                corrected = lerp(coord,mapped,_NNLilGradationStrength);
            }
            return lerp(col,corrected,_MainColorAdjustMask.Sample(mainSampler,uv).r);
        }
'''
# Common CGINCLUDE, after existing shared samplers and before the first ENDCG.
marker='\t\tSamplerState sampler_point_repeat;'
s=replace(s,marker,marker+'\n'+hlsl)
call='applyMainColor(poiFragData, poiMesh, poiCam, poiMods, mainTexture);'
assert s.count(call)==5
# Apply before tinting, as lilToon does, in each existing fragment pass.
s=s.replace(call,'mainTexture.rgb = NNLilApplyMainTone(mainTexture.rgb, mainUV, sampler_MainTex);\n\t\t\t\t'+call)
s=s.replace('NN Toon Shader v0.1.0 Alpha','NN Toon Shader v'+new)
put(shader,s)
schema=pkg/'Editor/NNToonSchema.json'
d=json.loads(read(schema))
newfields=[('_MainTexHSVG','HSV / Gamma','色相・彩度・明度・ガンマ'),('_MainColorAdjustMask','Color adjustment mask','色調補正マスク'),('_NNLilGradationTex','Gradation map','グラデーションマップ'),('_NNLilGradationStrength','Gradation strength','グラデーション強度')]
for name,label,jp in newfields:
    assert not any(p['name']==name for p in d['properties'])
    d['properties'].append(dict(name=name,label=label,jp=jp,group='Main',groupJp='メインカラー',section='lilToon Tone Correction',sectionJp='色調補正',toggle=False,options=[],values=[],keywords=[],textureKeyword='',uiBlock='main',uiSub='lilToon Tone Correction'))
put(schema,json.dumps(d,ensure_ascii=False,separators=(',',':')))
ins=pkg/'Editor/NNToonLilInspector.cs'
s=read(ins)
s=replace(s,'if(p.type==MaterialProperty.PropType.Texture) {','if(n=="_MainTexHSVG"){ DrawHSVG(p); return; }\n        if(p.type==MaterialProperty.PropType.Texture) {')
ui='''    // Adaptation of lilToon HSVG UI. Each slider updates only its component,
    // so multi-selection does not overwrite unrelated color settings.
    void DrawHSVG(MaterialProperty p) {
        string[] labels={T("色相","Hue"),T("彩度","Saturation"),T("明度","Value"),T("ガンマ","Gamma")};
        float[] lo={-0.5f,0f,0f,0.01f}, hi={0.5f,2f,2f,3f};
        foreach(int index in new[]{0,1,2,3}){
            var mats=editor.targets.OfType<Material>().ToArray();
            float current=p.vectorValue[index];
            bool mixed=EditorGUI.showMixedValue;
            EditorGUI.showMixedValue=mats.Any(m=>m.GetVector(p.name)[index]!=current);
            EditorGUI.BeginChangeCheck();
            float next=EditorGUILayout.Slider(Event.current.alt?p.name+"."+"xyzw"[index]:labels[index],current,lo[index],hi[index]);
            if(EditorGUI.EndChangeCheck()){
                editor.RegisterPropertyChangeUndo(labels[index]);
                foreach(var m in mats){Vector4 v=m.GetVector(p.name);v[index]=next;m.SetVector(p.name,v);EditorUtility.SetDirty(m);}
            }
            EditorGUI.showMixedValue=mixed;
        }
        if(GUILayout.Button(T("リセット","Reset"))){editor.RegisterPropertyChangeUndo("Reset HSV / Gamma");p.vectorValue=new Vector4(0,1,1,1);GUI.changed=true;}
    }
    void LilTone(){
        EditorGUILayout.BeginVertical(LilInspectorGUI.boxOuter);
        if(Sub("main_lil_tone",T("色調補正","Color adjustment"),true)){
            EditorGUILayout.BeginVertical(LilInspectorGUI.boxInnerHalf);
            Draw("_MainColorAdjustMask");
            EditorGUILayout.LabelField("HSV / Gamma",LilInspectorGUI.boldLabel);
            Draw("_MainTexHSVG");
            LilInspectorGUI.DrawLine();
            Row("_NNLilGradationTex+_NNLilGradationStrength");
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndVertical();
    }
'''
s=replace(s,'    void Row(string key)',ui+'    void Row(string key)')
s=replace(s,'Layer(T("色調補正","Color adjustment"),"_MainColorAdjustToggle","_MainHueShiftToggle","_MainHueShift");','LilTone();Layer(T("Poiyomi 色調整","Poiyomi Color Adjust"),"_MainColorAdjustToggle","_MainHueShiftToggle","_MainHueShift","_Saturation","_MainBrightness","_MainGamma","_MainColorAdjustTexture");')
s=s.replace(old,new)
put(ins,s)
p=pkg/'Editor/NNToonAlpha.cs'
put(p,read(p).replace(old,new))
m['version']=new
m['url']=m['url'].replace(old,new)
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
p=root/'docs/changelog.html'
s=read(p)
put(p,s.replace('<h2>'+old+'</h2>','<h2>'+new+'</h2><p>lilToonのHSV/Gamma補正、色調補正マスク、グラデーションマップを5つのフラグメントパスに統合。Poiyomi色調整は維持。Unity描画未検証。</p><h2>'+old+'</h2>'))
subprocess.run([sys.executable,str(root/'build_vpm.py')],check=True)
# Validate exact ZIP bytes and preservation of prior listing entries.
import zipfile, hashlib
idx=json.loads(read(root/'docs/index.json'))
versions=idx['packages'][m['name']]['versions']
assert old in versions and new in versions
bundle=root/'docs/packages'/f"{m['name']}-{new}.zip"
assert hashlib.sha256(bundle.read_bytes()).hexdigest()==versions[new]['zipSHA256']
with zipfile.ZipFile(bundle) as z:
    for p in pkg.rglob('*'):
        if p.is_file(): assert z.read(p.relative_to(pkg).as_posix())==p.read_bytes()
    assert z.testzip() is None
assert read(shader).count('mainTexture.rgb = NNLilApplyMainTone(')==5
print('Static checks passed; Unity compilation/rendering not tested.')
