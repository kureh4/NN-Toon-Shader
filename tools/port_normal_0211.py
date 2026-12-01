from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='80e50f356caf48c4f4dcb661c0d8dd12d6aa7ca8'
version='0.2.0-alpha.11'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
decl=['[Enum(Off,0,On,1)] _NNPoiRGBANormalEnabled ("RGBA Normal Enabled", Float) = 0']
uniform=['float _NNPoiRGBANormalEnabled;']
textures=[]
for c in 'RGBA':
    decl += [f'[Normal][NoScaleOffset] _NNPoiRGBA{c}NormalMap ("RGBA {c} Normal Map", 2D) = "bump" {{}}',f'_NNPoiRGBA{c}NormalStrength ("RGBA {c} Normal Strength", Range(0,2)) = 0']
    uniform += [f'float _NNPoiRGBA{c}NormalStrength;']
    textures += [f'TEXTURE2D(_NNPoiRGBA{c}NormalMap);']
added=props('\n'.join(decl));assert len(added)==9
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p); n=name(s)
    if '_NNPoiRGBAEnabled' not in props(s) or '_UseBumpMap' not in props(s):continue
    if any(x.lower() in n.lower() for x in ('Multi','Fur','Gem','FakeShadow','Lite','OutlineOnly','ltsother')):continue
    m=re.search(r'\bProperties\s*\{',s);assert m
    assert not added&props(s)
    put(p,s[:m.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[m.end():]);changed.append(p.relative_to(root).as_posix())
assert changed and 'package/Shader/lts.shader' in changed
inc=pkg/'Shader/Includes'
guard='!defined(LIL_MULTI) && !defined(LIL_FUR) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
edit(inc/'lil_common_input.hlsl','    float _NNPoiRGBAEnabled;','    float _NNPoiRGBAEnabled;\n    #if '+guard+'\n        '+'\n        '.join(uniform)+'\n    #endif')
edit(inc/'lil_common_input.hlsl','    TEXTURE2D(_NNPoiRGBAMask);','    TEXTURE2D(_NNPoiRGBAMask);\n    #if '+guard+'\n        '+'\n        '.join(textures)+'\n    #endif')
# Keep the existing tangent-space and feature guards; no new sampler states.
code='                #if '+guard+'\n                    if (_NNPoiRGBAEnabled > 0.5 && _NNPoiRGBANormalEnabled > 0.5)\n                    {\n                        float4 nnNormalMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));\n'
for c in 'RGBA':
    code+=f'''                        float nn{c}Weight = nnNormalMask.{c.lower()} * max(0.0, _NNPoiRGBA{c}NormalStrength);
                        if (nn{c}Weight > 0.0)
                        {{
                            float3 nn{c}Normal = lilUnpackNormalScale(LIL_SAMPLE_2D(_NNPoiRGBA{c}NormalMap, sampler_MainTex, fd.uvMain), nn{c}Weight);
                            normalmap = lilBlendNormal(normalmap, nn{c}Normal);
                        }}
'''
code+='                    }\n                #endif\n\n'
edit(inc/'lil_pass_forward_normal.hlsl','                fd.N = normalize(mul(normalmap, fd.TBN));',code+'                fd.N = normalize(mul(normalmap, fd.TBN));')
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
anchor='                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAEmissionEnabled")))'
edit(gui,anchor,'''                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBANormalEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別法線 / Normal", boldLabel);
                                                var nnNormal = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBANormalEnabled");
                                                m_MaterialEditor.ShaderProperty(nnNormal, "法線を有効");
                                                if(nnNormal.hasMixedValue || nnNormal.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalMap");
                                                        var strength = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"NormalStrength");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" ノーマルマップ"), tex);
                                                        m_MaterialEditor.ShaderProperty(strength, channel+" 法線強度");
                                                        if(tex.textureValue != null && !tex.hasMixedValue)
                                                        {
                                                            var importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(tex.textureValue)) as TextureImporter;
                                                            if(importer != null && importer.textureType != TextureImporterType.NormalMap)
                                                                EditorGUILayout.HelpBox(channel+" のテクスチャを Normal map としてインポートしてください。", MessageType.Warning);
                                                        }
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("メインUVを使用し、標準ノーマルにR/G/B/A順で合成します。標準法線機能がコンパイルされている通常描画パスが対象です。", MessageType.Info);
                                                }
                                            }
'''+anchor)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.10"','validatorVersion="0.2.0-alpha.11"')
anchor='                foreach(int mode in new[]{0,1,2,6})'
edit(v,anchor,'''                yield return new Probe{name="RGBA "+c+" normal",required=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBANormalEnabled","_NNPoiRGBA"+c+"NormalMap","_NNPoiRGBA"+c+"NormalStrength"},setup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);T(m,"_NNPoiRGBA"+c+"NormalMap",normal);F(m,"_NNPoiRGBA"+c+"NormalStrength",1);F(m,"_UseShadow",1);F(m,"_UseReflection",1);F(m,"_Smoothness",.7f);F(m,"_ShadowNormalStrength",1);},off=m=>F(m,"_NNPoiRGBANormalEnabled",0),on=m=>F(m,"_NNPoiRGBANormalEnabled",1)};
'''+anchor)
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.10'
m['version']=version;m['url']=m['url'].replace('alpha.10','alpha.11');m['description']='lilToon-first NN shader with masked per-channel tangent-space normal maps (standard forward paths); Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.10"','"0.2.0-alpha.11"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.10</h2>','<h2>0.2.0-alpha.11</h2><p>RGBAチャンネル別ノーマルマップ・強度を追加。標準法線対応の通常Forward描画が対象。初期値OFF、標準法線との合成、4チャンネルの自動検証を追加。Multi/Fur/Gem/Lite/Outline Only等は対象外。Unity実機未検証。</p><h2>0.2.0-alpha.10</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_pass_forward_normal.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==added,rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':changed,'shader_count':66,'new_properties':sorted(added),'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Normal feature must be compiled in standard forward path; Multi/Fur/Gem/Lite/Outline Only not supported','No PBR or per-channel albedo textures in this release','Four probes detect visual change, not correctness or VRChat build retention']}
put(root/'extension-0211-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.10' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
