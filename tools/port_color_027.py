"""Build alpha.7 from the verified alpha.6 source; no asset identity changes."""
from pathlib import Path
import json, re, subprocess, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='516534d2a8eb7c7a6e783850836893ab16882fbf'
version='0.2.0-alpha.7'
def git(*args): return subprocess.check_output(['git',*args],cwd=root)
def read(p): return p.read_text(encoding='utf-8-sig')
def put(p,s): p.write_text(s,encoding='utf-8')
def replace(p,a,b):
    s=read(p)
    assert s.count(a)==1,(str(p),a,s.count(a))
    put(p,s.replace(a,b))
def props(s): return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def shadername(s): return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
manifest=json.loads(read(pkg/'package.json'))
assert manifest['version']=='0.2.0-alpha.6'
declarations=['[Enum(Off,0,On,1)] _NNPoiRGBAEmissionEnabled ("RGBA Emission Enabled", Float) = 0']
uniforms=['float _NNPoiRGBAEmissionEnabled;']
for ch in 'RGBA':
    declarations += [f'[HDR] _NNPoiRGBA{ch}EmissionColor ("RGBA {ch} Emission Color", Color) = (0,0,0,1)',f'_NNPoiRGBA{ch}EmissionStrength ("RGBA {ch} Emission Strength", Range(0,10)) = 0']
    uniforms += [f'float4 _NNPoiRGBA{ch}EmissionColor;',f'float _NNPoiRGBA{ch}EmissionStrength;']
added=set(re.findall(r'(_NNPoi\w+)\s*\(', '\n'.join(declarations)))
assert len(added)==9
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p)
    if '_NNPoiRGBAEnabled' not in props(s): continue
    assert not (props(s)&added),p
    m=re.search(r'\bProperties\s*\{',s)
    assert m,p
    put(p,s[:m.end()]+'\n        '+'\n        '.join(declarations)+'\n'+s[m.end():])
    changed.append(p.relative_to(root).as_posix())
assert len(changed)==44,len(changed)
inc=pkg/'Shader/Includes'
replace(inc/'lil_common_input.hlsl','    float _NNPoiRGBAEnabled;','    float _NNPoiRGBAEnabled;\n    '+'\n    '.join(uniforms))
# Add only to the full forward base pass, not the additive light pass or alpha/depth passes.
# Existing lilToon emission is composited unchanged, using its native alpha handling.
anchor='            BEFORE_BLEND_EMISSION\n            OVERRIDE_BLEND_EMISSION'
new='''            #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)
                if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
                {
                    float4 nnEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
'''
for ch in 'RGBA':
    new+=f'                    fd.emissionColor += nnEmissionMask.{ch.lower()} * _NNPoiRGBA{ch}EmissionColor.rgb * max(0.0, _NNPoiRGBA{ch}EmissionStrength);\n'
new+='                }\n            #endif\n\n'+anchor
replace(inc/'lil_pass_forward_normal.hlsl',anchor,new)
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
anchor='''                                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend"), channel+" 合成方式");
                                            }
                                            EditorGUI.indentLevel--;'''
new=anchor.replace('                                            EditorGUI.indentLevel--;','''                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別発光 / Emission", boldLabel);
                                                var nnEmission = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAEmissionEnabled");
                                                m_MaterialEditor.ShaderProperty(nnEmission, "発光を有効");
                                                if(nnEmission.hasMixedValue || nnEmission.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionColor"), channel+" 発光色 (HDR)");
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"EmissionStrength"), channel+" 発光強度");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                }
                                            }
                                            EditorGUI.indentLevel--;''')
replace(gui,anchor,new)
# Guard existing chromatize UI against selections mixing unsupported variants.
replace(gui,'if(material.HasProperty("_NNPoiChromatize"))','if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiChromatize")))')
replace(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.6"','"0.2.0-alpha.7"')
manifest['version']=version
manifest['description']='lilToon-first NN shader with OKLab hue, RGBA albedo and per-channel RGBA emission (forward base); Unity validation pending.'
manifest['url']=manifest['url'].replace('alpha.6','alpha.7')
put(pkg/'package.json',json.dumps(manifest,ensure_ascii=False,indent=2)+'\n')
changelog=root/'docs/changelog.html'
replace(changelog,'<h2>0.2.0-alpha.6</h2>','<h2>0.2.0-alpha.7</h2><p>RGBAマスクのR/G/B/A別HDR発光色・強度を通常Forward Baseに追加。初期値OFF、既存発光と加算合成。複数選択時の色度補正UIを修正。シェーダー名・GUID・旧版を保持。Unity実機未検証。Fur/Gem/Lite等の専用パス、標準焼き込み、RGBA法線・PBRは未対応。</p><h2>0.2.0-alpha.6</h2>')
# Regression checks against the exact previously shipped commit.
previous=git('ls-tree','-r','--name-only',base,'package').decode().splitlines()
for rel in previous:
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if p.suffix=='.meta' or rel.startswith('package/Shaders/'):
        assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig'); now=read(p)
        assert shadername(old)==shadername(now),rel
        assert props(old)<=props(now),rel
        if rel in changed: assert props(now)-props(old)==added,rel
        else: assert p.read_bytes()==before,rel
assert len(list(pkg.rglob('*.shader')))==66
assert all('= 0' in x for x in declarations if 'Strength' in x or 'Enabled' in x)
# Audit upstream property sets independently, including the upstream name mapping.
up=root/'.upstream-lil'/'Assets/lilToon'
assert git('-C',str(root/'.upstream-lil'),'rev-parse','HEAD').decode().strip()=='e698a2f791bd28dd1aabf227c74f14bedeca3587'
missing=[]; checked=0
for p in up.rglob('*.shader'):
    rel=p.relative_to(up)
    target=pkg/Path(*[x.replace('lilToon','NNToon').replace('.lilcontainer','.nncontainer') for x in rel.parts])
    if not target.is_file():
        missing.append({'file':str(rel),'missing_file':True}); continue
    old=props(read(p)); current=props(read(target))
    checked+=1
    if old-current: missing.append({'file':str(rel),'properties':sorted(old-current)})
# Record differences; do not claim rendering equivalence from property presence.
report={'version':version,'shader_files_with_new_properties':len(changed),'shader_count':66,'existing_meta_unchanged':True,'legacy_shader_bytes_unchanged':True,'existing_properties_preserved':True,'shader_names_unchanged':True,'upstream_shader_property_sets_checked':checked,'upstream_missing_properties_or_files':missing,'unity_tested':False,'render_tested':False,'limitations':['Emission implemented in full forward base normal pass only; dedicated fur/gem/lite and other paths not verified or implemented','RGBA normal/PBR/per-channel textures and standard baking not implemented','Property audit does not prove rendering or Inspector parity']}
put(root/'extension-027-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{manifest['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][manifest['name']]['versions']
assert '0.2.0-alpha.6' in idx and version in idx
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file(): assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False,indent=2))
