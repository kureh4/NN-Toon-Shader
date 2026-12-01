from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='85089c6c5d75167da06239872752a9159f9911c2'
version='0.2.0-alpha.12'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
decl=['[Enum(Off,0,On,1)] _NNPoiRGBAPBREnabled ("RGBA PBR Enabled", Float) = 0']
uniform=['float _NNPoiRGBAPBREnabled;']
for c in 'RGBA':
    for param,default in [('Metallic',0),('Smoothness',0.5)]:
        for suffix,val in [('',default),('Weight',0)]:
            prop=f'_NNPoiRGBA{c}{param}{suffix}'
            decl.append(f'{prop} ("RGBA {c} {param} {suffix}", Range(0,1)) = {val}')
            uniform.append(f'float {prop};')
added=props('\n'.join(decl));assert len(added)==17
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p);n=name(s)
    if not {'_NNPoiRGBANormalEnabled','_UseReflection','_Metallic','_Smoothness'}<=props(s):continue
    if 'refraction' in n.lower():continue
    match=re.search(r'\bProperties\s*\{',s);assert match
    assert not added&props(s)
    put(p,s[:match.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[match.end():])
    changed.append(p.relative_to(root).as_posix())
assert 'package/Shader/lts.shader' in changed
guard='!defined(LIL_MULTI) && !defined(LIL_FUR) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER) && !defined(LIL_REFRACTION) && !defined(LIL_REFRACTION_BLUR2)'
inc=pkg/'Shader/Includes'
edit(inc/'lil_common_input.hlsl','    float _NNPoiRGBAEnabled;','    float _NNPoiRGBAEnabled;\n    #if '+guard+'\n        '+'\n        '.join(uniform)+'\n    #endif')
frag=inc/'lil_common_frag.hlsl'
anchor='            float3 reflectCol = 0;\n            // Smoothness'
edit(frag,anchor,'''            float3 reflectCol = 0;
            #if '''+guard+'''
                bool nnPBRActive = _NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAPBREnabled > 0.5;
                float4 nnPBRMask = 0;
                if (nnPBRActive) nnPBRMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, samp, fd.uvMain));
            #endif
            // Smoothness''')
def blend(param,var,indent):
    pad=' '*indent
    lines=[pad+'#if '+guard,pad+'    if (nnPBRActive)',pad+'    {']
    for c in 'RGBA':
        weight=f'saturate(nnPBRMask.{c.lower()} * _NNPoiRGBA{c}{param}Weight)'
        lines.append(pad+f'        {var} = lerp({var}, saturate(_NNPoiRGBA{c}{param}), {weight});')
    lines.extend([pad+'    }',pad+'#endif'])
    return '\n'.join(lines)+'\n'
anchor='                GSAAForSmoothness(fd.smoothness, fd.N, _GSAAStrength);'
edit(frag,anchor,blend('Smoothness','fd.smoothness',16)+anchor)
anchor='            fd.col.rgb = fd.col.rgb - metallic * fd.col.rgb;'
edit(frag,anchor,blend('Metallic','metallic',12)+anchor)
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
anchor='                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBANormalEnabled")))'
edit(gui,anchor,'''                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAPBREnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別反射 / PBR", boldLabel);
                                                var nnPBR = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBAPBREnabled");
                                                m_MaterialEditor.ShaderProperty(nnPBR, "反射パラメーターを有効");
                                                if(nnPBR.hasMixedValue || nnPBR.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    if(m_MaterialEditor.targets.Any(t => t is Material mt && mt.HasProperty("_UseReflection") && mt.GetInt("_UseReflection") == 0))
                                                        EditorGUILayout.HelpBox("標準の反射設定を有効にしてください。", MessageType.Warning);
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        EditorGUILayout.LabelField(channel+" チャンネル", boldLabel);
                                                        foreach(string field in new[]{"Metallic","Smoothness"})
                                                        {
                                                            string label = field == "Metallic" ? "金属度" : "滑らかさ";
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field), label);
                                                            m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+field+"Weight"), label+" 合成強度");
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("標準の反射値・反射マップを基準に、R/G/B/A順でマスク合成します。合成強度0では元の値を維持します。", MessageType.Info);
                                                }
                                            }
'''+anchor)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.11"','validatorVersion="0.2.0-alpha.12"')
anchor='                foreach(int mode in new[]{0,1,2,6})'
edit(v,anchor,'''                foreach(string field in new[]{"Metallic","Smoothness"})
                {
                    string f=field;
                    string value="_NNPoiRGBA"+c+f;
                    yield return new Probe{name="RGBA "+c+" "+f,required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBAPBREnabled","_UseReflection",value,value+"Weight"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);F(m,"_UseReflection",1);F(m,"_ApplySpecular",1);F(m,"_ApplyReflection",1);F(m,"_SpecularToon",0);F(m,"_Metallic",.05f);F(m,"_Smoothness",.2f);F(m,value,.9f);F(m,value+"Weight",1);},off=m=>F(m,"_NNPoiRGBAPBREnabled",0),on=m=>F(m,"_NNPoiRGBAPBREnabled",1)};
                }
'''+anchor)
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.11'
m['version']=version;m['url']=m['url'].replace('alpha.11','alpha.12');m['description']='lilToon-first NN shader with masked per-channel metallic and smoothness; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.11"','"0.2.0-alpha.12"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.11</h2>','<h2>0.2.0-alpha.12</h2><p>RGBAチャンネル別Metallic・Smoothnessと独立した合成強度を追加。標準反射マップ適用後にR/G/B/A順で合成。初期値OFF。通常Forwardの反射機能が対象。8種類の自動描画検査を追加。Multi/Fur/Gem/Lite/Outline Only/Refraction等は未対応。Unity実機未検証。</p><h2>0.2.0-alpha.11</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==added,rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Uses stock reflection feature; Multi/Fur/Gem/Lite/Outline Only/Refraction unsupported','Eight feature probes check change, not exact physical accuracy','No per-channel material textures yet']}
put(root/'extension-0212-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.11' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
