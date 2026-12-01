from pathlib import Path
import json, re, subprocess, zipfile, hashlib
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='c401f84fea99c926608a3af4deb6205a5eabcec9'
def git(*args): return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def replace(p,a,b):
    s=read(p); assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
props=[
    '[Enum(Off,0,On,1)] _NNPoiHueEnabled ("Poiyomi Hue Enabled", Float) = 0',
    '[Enum(Select,0,Shift,1)] _NNPoiHueMode ("Poiyomi Hue Mode", Float) = 1',
    '_NNPoiHue ("Poiyomi OKLab Hue", Range(0,1)) = 0',
    '_NNPoiHueSpeed ("Poiyomi Hue Speed", Range(-5,5)) = 0',
    '[Enum(Off,0,On,1)] _NNPoiRGBAEnabled ("Poiyomi RGBA Enabled", Float) = 0',
    '[NoScaleOffset] _NNPoiRGBAMask ("Poiyomi RGBA Mask", 2D) = "black" {}',
]
for ch in 'RGBA':
    props.append(f'_NNPoiRGBA{ch}Color ("Poiyomi RGBA {ch} Color", Color) = (1,1,1,0)')
    props.append(f'[Enum(Normal,0,Darken,1,Multiply,2,Screen,6)] _NNPoiRGBA{ch}Blend ("Poiyomi RGBA {ch} Blend", Float) = 0')
names=set(re.findall(r'(_NNPoi\w+)\s*\(', '\n'.join(props)))
assert len(names)==14
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p)
    if not re.search(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*_NNPoiChromatize\s*\(',s):continue
    # The previous Chromatize port uses the same common full-shader guard.
    shader_name=re.search(r'\bShader\s+"([^"]+)"',s).group(1)
    if re.search(r'lite|gem|fakeshadow|baker|dummy',shader_name,re.I):continue
    assert not any(x in s for x in names),p
    match=re.search(r'\bProperties\s*\{',s)
    assert match,p
    put(p,s[:match.end()]+'\n        '+'\n        '.join(props)+'\n'+s[match.end():])
    changed.append(p.relative_to(root).as_posix())
assert 'package/Shader/lts.shader' in changed
assert len(changed)>20,len(changed)
inc=pkg/'Shader/Includes'
guard='!defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
decl='    float _NNPoiChromatize;'
decls=['float _NNPoiHueEnabled;','float _NNPoiHueMode;','float _NNPoiHue;','float _NNPoiHueSpeed;','float _NNPoiRGBAEnabled;']
for ch in 'RGBA':
    decls.extend([f'float4 _NNPoiRGBA{ch}Color;',f'float _NNPoiRGBA{ch}Blend;'])
replace(inc/'lil_common_input.hlsl',decl,decl+'\n    '+'\n    '.join(decls))
replace(inc/'lil_common_input.hlsl','#if defined(LIL_CUSTOM_TEXTURES)','#if '+guard+'\n    TEXTURE2D(_NNPoiRGBAMask);\n#endif\n\n#if defined(LIL_CUSTOM_TEXTURES)')
frag=inc/'lil_common_frag.hlsl'
a='    #define NN_POI_MAIN_CHROMATIZE fd.col.rgb = NNPoiChromatizeMain(fd.col.rgb, _NNPoiChromatize);'
# Apply RGBA on the main albedo after original lilToon main tone correction
# and the existing Chromatize port, before 2nd/3rd layers.
new=a+'\n    #define NN_POI_MAIN_EXTENSIONS \\\n        fd.col.rgb = NNPoiHueMain(fd.col.rgb, _NNPoiHueEnabled, _NNPoiHue, _NNPoiHueSpeed, _NNPoiHueMode); \\\n        if (_NNPoiRGBAEnabled > 0.5) { \\\n            float4 nnPoiMask = LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain); \\\n'
for ch in 'RGBA':
    new+=f'            fd.col.rgb = NNPoiRGBAColor(fd.col.rgb, nnPoiMask.{ch.lower()}, _NNPoiRGBA{ch}Color, _NNPoiRGBA{ch}Blend); \\\n'
new+='        }'
replace(frag,a,new)
replace(frag,'    #define NN_POI_MAIN_CHROMATIZE\n#endif','    #define NN_POI_MAIN_CHROMATIZE\n    #define NN_POI_MAIN_EXTENSIONS\n#endif')
replace(frag,'        NN_POI_MAIN_CHROMATIZE\n#endif','        NN_POI_MAIN_CHROMATIZE \\\n        NN_POI_MAIN_EXTENSIONS\n#endif')
# No file paths, shader names or meta GUIDs may change.
def property_names(s):
    return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
previous=git('ls-tree','-r','--name-only',base,'package').decode().splitlines()
for rel in previous:
    p=root/rel
    assert p.is_file(),rel
    if p.suffix=='.meta' or rel.startswith('package/Shaders/'):
        assert p.read_bytes()==git('show',base+':'+rel),rel
    if p.suffix=='.shader':
        before=git('show',base+':'+rel).decode('utf-8-sig')
        after=read(p)
        assert re.search(r'\bShader\s+"([^"]+)"',before).group(1)==re.search(r'\bShader\s+"([^"]+)"',after).group(1),rel
        assert property_names(before)<=property_names(after),rel
        if rel in changed:assert property_names(after)-property_names(before)==names,rel
        else:assert p.read_bytes()==git('show',base+':'+rel),rel
assert len(list(pkg.rglob('*.shader')))==66
assert 'guid: 85bbe0cf0d35f139d741541a9fba126d' in read(pkg/'Shader/lts.shader.meta')
assert 'guid: 97d547cc6363a5de5fc9f4ec22f89c3b' in read(pkg/'Shaders/NNToon.shader.meta')
assert 'if (enabled < 0.5) return rgb;' in read(inc/'NNPoiChromatize.hlsl')
assert 'if (alpha <= 0.0) return baseColor;' in read(inc/'NNPoiChromatize.hlsl')
assert 'if (_NNPoiRGBAEnabled > 0.5)' in read(frag)
manifest=json.loads(read(pkg/'package.json'))
assert manifest['version']=='0.2.0-alpha.6'
subprocess.run(['python3',str(root/'build_vpm.py')],check=True,cwd=root)
z=root/'docs/packages'/f"{manifest['name']}-{manifest['version']}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][manifest['name']]['versions']
assert '0.2.0-alpha.5' in idx and manifest['version'] in idx
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[manifest['version']]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':manifest['version'],'features':['OKLab hue shift/select and time animation','RGBA albedo masking: Normal/Darken/Multiply/Screen'],'updated_shader_files':len(changed),'existing_shader_count':66,'shader_names_unchanged':True,'all_existing_meta_files_unchanged':True,'old_compatibility_shader_byte_identical':True,'existing_properties_preserved':True,'default_off':True,'unity_tested':False,'render_tested':False,'limitations':['RGBA emission, normal, PBR, per-channel textures and global mask routing not ported','Lite/Gem/FakeShadow/baker not supported','No Unity runtime or shader compilation test']}
put(root/'extension-026-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print(json.dumps(report,ensure_ascii=False,indent=2))
