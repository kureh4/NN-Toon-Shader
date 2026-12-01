from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='2d81f2d14eb6147b40bb6bd8fce659759e08cff9'
version='0.2.0-alpha.19'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Gem has its own forward pass: retain native dielectric reflection and
# expose only the parameters that actually participate in that pass.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoi(?:Hue\w*|RGBA\w*)\s*\(',line) and 'Metallic' not in line]
newprops=props('\n'.join(decl))
assert len(newprops)==50,(len(newprops),newprops)
changed=[];per_file={}
for file in ('lts_gem.shader','ltsmulti_gem.shader'):
    p=pkg/'Shader'/file;s=read(p);prev=props(s)
    use=[x for x in decl if not props(x)&prev]
    new=props('\n'.join(use));assert new==newprops
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(use)+'\n'+s[match.end():])
    rel=p.relative_to(root).as_posix();changed.append(rel);per_file[rel]=new
added=set().union(*per_file.values())
inc=pkg/'Shader/Includes'
guard='!defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
gg=guard.replace(' && !defined(LIL_GEM)','')
# Widen only NN-specific blocks, not stock Gem lighting or feature guards.
p=inc/'lil_common_input.hlsl';s=read(p)
assert s.count(guard)==7
put(p,s.replace(guard,gg))
p=inc/'lil_common_frag.hlsl';s=read(p)
start=s.index('#if '+guard+'\n    #include "NNPoiChromatize.hlsl"')
end=s.index('#if !defined(OVERRIDE_MAIN)',start)
block=s[start:end]
assert block.count(guard)==2
block=block.replace(guard,gg).replace('defined(LIL_PASS_FORWARD_FUR_INCLUDED))','defined(LIL_PASS_FORWARD_FUR_INCLUDED) || (defined(LIL_PASS_FORWARD_GEM_INCLUDED) && !defined(LIL_GEM_PRE)))')
put(p,s[:start]+block+s[end:])
# Reuse the already-tested tangent-space normal composition.
normal=read(inc/'lil_pass_forward_normal.hlsl')
start=normal.index('                #if '+guard+'\n                    if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBANormalEnabled > 0.5)')
end=normal.index('\n                #endif',start)+len('\n                #endif')
normalblock=normal[start:end].replace(guard,gg)
normalblock='\n'.join(x[4:] if x.startswith('    ') else x for x in normalblock.splitlines())
p=inc/'lil_pass_forward_gem.hlsl'
edit(p,'            fd.N = mul(normalmap, fd.TBN);',normalblock+'\n            fd.N = mul(normalmap, fd.TBN);')
# Gem's environment reflection always runs. Apply mask after the stock
# smoothness texture, without requiring the unused _UseReflection toggle.
anchor='        fd.perceptualRoughness = fd.perceptualRoughness - fd.smoothness * fd.perceptualRoughness;'
code='''        if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAPBREnabled > 0.5)
        {
            float4 nnGemMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
'''
for c in 'RGBA':
    code+=f'            fd.smoothness = lerp(fd.smoothness, saturate(_NNPoiRGBA{c}Smoothness), saturate(nnGemMask.{c.lower()} * _NNPoiRGBA{c}SmoothnessWeight));\n'
code+='        }\n'
edit(p,anchor,code+anchor)
# Reuse standard emission accumulation rather than replacing Gem's blend.
anchor='        BEFORE_BLEND_EMISSION\n        OVERRIDE_BLEND_EMISSION'
code='''        #if !defined(LIL_PASS_FORWARDADD)
            if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
            {
                float4 nnGemEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
'''
for c in 'RGBA':
    code+=f'                fd.emissionColor += nnGemEmissionMask.{c.lower()} * _NNPoiRGBA{c}EmissionColor.rgb * max(0.0, _NNPoiRGBA{c}EmissionStrength);\n'
code+='            }\n        #endif\n'
edit(p,anchor,code+anchor)
# Gem Inspector has a separate main-color block. Share the existing NN
# controls by extracting a helper, not copying hundreds of lines.
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
s=read(gui)
start=s.index('                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))')
end=s.index('                                    EditorGUILayout.EndVertical();',start)
block=s[start:end]
assert 'nnEmission' in block and 'nnNormal' in block
block=block.replace('if(m_MaterialEditor.targets.Any(t => t is Material mt && mt.HasProperty("_UseReflection") && mt.GetInt("_UseReflection") == 0))','if(!isGem && m_MaterialEditor.targets.Any(t => t is Material mt && mt.HasProperty("_UseReflection") && mt.GetInt("_UseReflection") == 0))')
block=block.replace('foreach(string field in new[]{"Metallic","Smoothness"})','foreach(string field in new[]{"Metallic","Smoothness"}.Where(f => m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBA"+channel+f))))')
block=block.replace('EditorGUILayout.LabelField("RGBA チャンネル別反射 / PBR", boldLabel);','EditorGUILayout.LabelField(isGem ? "RGBA 宝石の反射 / Smoothness" : "RGBA チャンネル別反射 / PBR", boldLabel);')
block=block.replace('EditorGUILayout.HelpBox("標準の反射値・反射マップを基準に、R/G/B/A順でマスク合成します。合成強度0では元の値を維持します。Refraction BlurではSmoothnessが屈折のぼけにも反映されます。", MessageType.Info);','EditorGUILayout.HelpBox(isGem ? "宝石専用の環境反射の粗さに適用します。標準の反射トグルは不要です。Metallicは対象外です。" : "標準の反射値・反射マップを基準に、R/G/B/A順でマスク合成します。合成強度0では元の値を維持します。Refraction BlurではSmoothnessが屈折のぼけにも反映されます。", MessageType.Info);')
# Keep local variable scope and existing layout exactly; insert same guarded
# block into Gem branch. Both branches use the same generated source block.
s=s[:start]+block+s[end:]
anchor='                                    LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);\n                                    EditorGUILayout.EndVertical();'
assert s.count(anchor)==1
s=s.replace(anchor,'                                    LocalizedPropertyTexture(mainColorRGBAContent, mainTex, mainColor);\n'+block+'                                    EditorGUILayout.EndVertical();')
put(gui,s)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.18"','validatorVersion="0.2.0-alpha.19"')
# Gem has real custom optics; ordinary surface probes with stock properties
# unused by this forward pass are explicitly not applicable.
edit(v,'        static bool SurfaceOnlyProbe(string name)','''        static bool GemUnsupportedProbe(string name)
        {
            return new[]{"HSV/Gamma","_UseMain2ndTex","_UseMain3rdTex","_UseShadow","_UseBacklight","_UseRimShade","_UseReflection","_UseParallax"}.Contains(name);
        }
        static IEnumerable<Probe> GemProbes()
        {
            Action<Material> setup=m=>{C(m,"_Color",new Color(.45f,.6f,.8f,1));F(m,"_GemEnvContrast",1.5f);F(m,"_RefractionStrength",.4f);};
            yield return new Probe{name="Gem Refraction Strength",required=new[]{"_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionStrength",0),on=m=>F(m,"_RefractionStrength",.8f),fine=true};
            yield return new Probe{name="Gem Fresnel",required=new[]{"_RefractionFresnelPower","_RefractionStrength"},setup=setup,off=m=>F(m,"_RefractionFresnelPower",.1f),on=m=>F(m,"_RefractionFresnelPower",3),fine=true};
            yield return new Probe{name="Gem Chromatic Aberration",required=new[]{"_GemChromaticAberration"},setup=setup,off=m=>F(m,"_GemChromaticAberration",0),on=m=>F(m,"_GemChromaticAberration",.35f),fine=true};
            yield return new Probe{name="Gem Environment Contrast",required=new[]{"_GemEnvContrast"},setup=setup,off=m=>F(m,"_GemEnvContrast",1),on=m=>F(m,"_GemEnvContrast",3),fine=true};
            yield return new Probe{name="Gem Environment Color",required=new[]{"_GemEnvColor"},setup=setup,off=m=>C(m,"_GemEnvColor",Color.white),on=m=>C(m,"_GemEnvColor",new Color(.15f,.8f,.4f,1)),fine=true};
            yield return new Probe{name="Gem Smoothness",required=new[]{"_Smoothness"},setup=setup,off=m=>F(m,"_Smoothness",0),on=m=>F(m,"_Smoothness",1),fine=true};
            yield return new Probe{name="Gem Particle Color",required=new[]{"_GemParticleColor","_GemParticleLoop"},setup=m=>{setup(m);F(m,"_GemParticleLoop",8);},off=m=>C(m,"_GemParticleColor",Color.black),on=m=>C(m,"_GemParticleColor",new Color(4,2,1,1)),fine=true};
            yield return new Probe{name="Gem Particle Loop",required=new[]{"_GemParticleColor","_GemParticleLoop"},setup=m=>{setup(m);C(m,"_GemParticleColor",new Color(4,2,1,1));},off=m=>F(m,"_GemParticleLoop",4),on=m=>F(m,"_GemParticleLoop",12),fine=true};
        }
        static bool SurfaceOnlyProbe(string name)''')
edit(v,'                        if(s.name.Contains("Refraction")) probes=probes.Concat(RefractionProbes(masks,s.name.Contains("RefractionBlur")));','''                        if(s.name.Contains("Refraction")) probes=probes.Concat(RefractionProbes(masks,s.name.Contains("RefractionBlur")));
                        bool gem=s.name.Contains("Gem");
                        if(gem) probes=probes.Concat(GemProbes());''')
edit(v,'                            if(outlineOnly && !p.name.StartsWith("Outline ")','''                            if(gem && GemUnsupportedProbe(p.name))
                            {Add(report,s,p.name,"対象外","Gem専用パスでは通常表面機能は使用しない");continue;}
                            if(outlineOnly && !p.name.StartsWith("Outline ")''')
edit(v,'                                bool refractProbe=p.name.StartsWith("Refraction ");','                                bool refractProbe=p.name.StartsWith("Refraction ") || (gem && (p.name.StartsWith("Gem ") || p.required.Any(k=>k.StartsWith("_NNPoi"))));')
# The existing PBR probe needs _UseReflection only on standard surfaces;
# property still exists on Gem but is not used by its rendering path.
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.18'
m['version']=version;m['url']=m['url'].replace('alpha.18','alpha.19');m['description']='lilToon-first NN shader with Gem and MultiGem RGBA color, texture, emission, normals and smoothness; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.18"','"0.2.0-alpha.19"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.18</h2>','<h2>0.2.0-alpha.19</h2><p>Gem/MultiGemにOKLab・RGBA色合成・個別テクスチャ・法線・発光・Smoothnessを追加。宝石専用屈折・反射・粒子検証16件を追加。通常表面専用機能は対象外。Metallicは未対応。Unity実機未検証。</p><h2>0.2.0-alpha.18</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl','package/Shader/Includes/lil_pass_forward_gem.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Gem uses native dielectric reflection; metallic not exposed; smoothness affects environment reflection','Gem standard surface-only features excluded from render probes; native properties retained','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0219-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.18' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
