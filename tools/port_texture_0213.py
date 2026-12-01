from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='1e7b97d66140a09a0eee5f4888261caab6981323'
version='0.2.0-alpha.13'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
decl=['[Enum(Off,0,On,1)] _NNPoiRGBATextureEnabled ("RGBA Texture Enabled", Float) = 0']
uniform=['float _NNPoiRGBATextureEnabled;']
textures=[]
for c in 'RGBA':
    prop=f'_NNPoiRGBA{c}AlbedoTex'
    decl += [f'{prop} ("RGBA {c} Albedo Texture", 2D) = "white" {{}}',f'_NNPoiRGBA{c}TextureWeight ("RGBA {c} Texture Influence", Range(0,1)) = 0']
    uniform += [f'float4 {prop}_ST;',f'float _NNPoiRGBA{c}TextureWeight;']
    textures += [f'TEXTURE2D({prop});']
added=props('\n'.join(decl));assert len(added)==9
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p)
    if '_NNPoiRGBANormalEnabled' not in props(s):continue
    match=re.search(r'\bProperties\s*\{',s);assert match
    assert not added&props(s)
    put(p,s[:match.end()]+'\n        '+'\n        '.join(decl)+'\n'+s[match.end():])
    changed.append(p.relative_to(root).as_posix())
assert len(changed)==31 and 'package/Shader/lts.shader' in changed
guard='!defined(LIL_MULTI) && !defined(LIL_FUR) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
inc=pkg/'Shader/Includes'
edit(inc/'lil_common_input.hlsl','    float _NNPoiRGBAEnabled;','    float _NNPoiRGBAEnabled;\n    #if '+guard+'\n        '+'\n        '.join(uniform)+'\n    #endif')
edit(inc/'lil_common_input.hlsl','    TEXTURE2D(_NNPoiRGBAMask);','    TEXTURE2D(_NNPoiRGBAMask);\n    #if '+guard+'\n        '+'\n        '.join(textures)+'\n    #endif')
frag=inc/'lil_common_frag.hlsl'
anchor='    #define NN_POI_MAIN_EXTENSIONS'
# Use existing RGBA color layer semantics: texture modulates its RGB and alpha.
# Keep texture sampling out of depth, shadow, meta and special shader passes.
lines=['    #if defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+guard,'        #define NN_POI_TEXTURE_TINT(CH, C, M) \\','            float4 C = _NNPoiRGBA##CH##Color; \\','            if (_NNPoiRGBATextureEnabled > 0.5 && _NNPoiRGBA##CH##TextureWeight > 0.0 && M > 0.0 && C.a > 0.0) { \\','                float4 nnLayerTex = LIL_SAMPLE_2D(_NNPoiRGBA##CH##AlbedoTex, sampler_MainTex, fd.uvMain * _NNPoiRGBA##CH##AlbedoTex_ST.xy + _NNPoiRGBA##CH##AlbedoTex_ST.zw); \\','                C *= lerp(float4(1,1,1,1), nnLayerTex, saturate(_NNPoiRGBA##CH##TextureWeight)); \\','            }','    #else','        #define NN_POI_TEXTURE_TINT(CH, C, M) float4 C = _NNPoiRGBA##CH##Color;','    #endif']
# Avoid token-pasting inside other macros on Unity shader preprocessors: emit per-channel literal macros instead.
lines=['    #if defined(LIL_PASS_FORWARD_NORMAL_INCLUDED) && '+guard]
for c in 'RGBA':
    prefix=f'_NNPoiRGBA{c}'
    lines.extend([f'        #define NN_POI_TEXTURE_TINT_{c} \\',f'            float4 nnTint{c} = {prefix}Color; \\',f'            if (_NNPoiRGBATextureEnabled > 0.5 && {prefix}TextureWeight > 0.0 && nnPoiMask.{c.lower()} > 0.0 && nnTint{c}.a > 0.0) {{ \\',f'                float4 nnLayer{c} = LIL_SAMPLE_2D({prefix}AlbedoTex, sampler_MainTex, fd.uvMain * {prefix}AlbedoTex_ST.xy + {prefix}AlbedoTex_ST.zw); \\',f'                nnTint{c} *= lerp(float4(1,1,1,1), nnLayer{c}, saturate({prefix}TextureWeight)); \\','            }'])
lines.append('    #else')
for c in 'RGBA':lines.append(f'        #define NN_POI_TEXTURE_TINT_{c} float4 nnTint{c} = _NNPoiRGBA{c}Color;')
lines.append('    #endif')
# Anchor with continuation to avoid the empty fallback macro.
anchor='    #define NN_POI_MAIN_EXTENSIONS \\\n'
edit(frag,anchor,'\n'.join(lines)+'\n'+anchor)
for c in 'RGBA':
    anchor=f'            fd.col.rgb = NNPoiRGBAColor(fd.col.rgb, nnPoiMask.{c.lower()}, _NNPoiRGBA{c}Color, _NNPoiRGBA{c}Blend);'
    edit(frag,anchor,f'            NN_POI_TEXTURE_TINT_{c} \\\n'+anchor.replace(f'_NNPoiRGBA{c}Color',f'nnTint{c}'))
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
anchor='                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBAPBREnabled")))'
edit(gui,anchor,'''                                            if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiRGBATextureEnabled")))
                                            {
                                                lilEditorGUI.DrawLine();
                                                EditorGUILayout.LabelField("RGBA チャンネル別テクスチャ / Albedo", boldLabel);
                                                var nnTexEnabled = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBATextureEnabled");
                                                m_MaterialEditor.ShaderProperty(nnTexEnabled, "個別テクスチャを有効");
                                                if(nnTexEnabled.hasMixedValue || nnTexEnabled.floatValue > 0.5f)
                                                {
                                                    EditorGUI.indentLevel++;
                                                    foreach(string channel in new[]{"R","G","B","A"})
                                                    {
                                                        var tex = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"AlbedoTex");
                                                        m_MaterialEditor.TexturePropertySingleLine(new GUIContent(channel+" カラーテクスチャ"),tex);
                                                        m_MaterialEditor.TextureScaleOffsetProperty(tex);
                                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"TextureWeight"), channel+" テクスチャ適用率");
                                                    }
                                                    EditorGUI.indentLevel--;
                                                    EditorGUILayout.HelpBox("上の各チャンネルの色（Alphaは合成強度）とテクスチャRGBAを乗算します。色のAlphaが0なら表示されません。適用率0では従来の単色合成のままです。メインUVに個別のTiling/Offsetを追加します。", MessageType.Info);
                                                }
                                            }
'''+anchor)
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.12"','validatorVersion="0.2.0-alpha.13"')
anchor='                foreach(int mode in new[]{0,1,2,6})'
edit(v,anchor,'''                string texProp="_NNPoiRGBA"+c+"AlbedoTex", texWeight="_NNPoiRGBA"+c+"TextureWeight";
                var texRequired=new[]{"_NNPoiRGBAEnabled","_NNPoiRGBAMask","_NNPoiRGBATextureEnabled","_NNPoiRGBA"+c+"Color","_NNPoiRGBA"+c+"Blend",texProp,texWeight};
                Action<Material> textureSetup=m=>{T(m,"_NNPoiRGBAMask",mask);F(m,"_NNPoiRGBAEnabled",1);C(m,"_NNPoiRGBA"+c+"Color",Color.white);F(m,"_NNPoiRGBA"+c+"Blend",0);T(m,texProp,pattern);F(m,texWeight,1);F(m,"_NNPoiRGBATextureEnabled",1);m.SetTextureScale(texProp,Vector2.one);m.SetTextureOffset(texProp,Vector2.zero);};
                yield return new Probe{name="RGBA "+c+" albedo texture",required=texRequired,setup=textureSetup,off=m=>F(m,"_NNPoiRGBATextureEnabled",0),on=m=>F(m,"_NNPoiRGBATextureEnabled",1)};
                yield return new Probe{name="RGBA "+c+" texture scale",required=texRequired,setup=textureSetup,off=m=>m.SetTextureScale(texProp,Vector2.one),on=m=>m.SetTextureScale(texProp,new Vector2(2,3))};
                yield return new Probe{name="RGBA "+c+" texture offset",required=texRequired,setup=textureSetup,off=m=>m.SetTextureOffset(texProp,Vector2.zero),on=m=>m.SetTextureOffset(texProp,new Vector2(.31f,.23f))};
                yield return new Probe{name="RGBA "+c+" texture influence",required=texRequired,setup=textureSetup,off=m=>F(m,texWeight,0),on=m=>F(m,texWeight,.5f)};
'''+anchor)
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.12'
m['version']=version;m['url']=m['url'].replace('alpha.12','alpha.13');m['description']='lilToon-first NN shader with masked per-channel albedo textures and UV transforms; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.12"','"0.2.0-alpha.13"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.12</h2>','<h2>0.2.0-alpha.13</h2><p>RGBAチャンネル別カラーテクスチャ、Tiling/Offset、適用率を追加。既存RGBA色とテクスチャRGBAを乗算。初期値OFF。通常Forward描画が対象。16種類の描画検査を追加。特殊パス未対応、Unity実機未検証。</p><h2>0.2.0-alpha.12</h2>')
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
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Texture modulates existing RGBA tint and alpha; tint alpha must be nonzero','Standard forward paths only; special passes and baking unsupported','16 probes detect changes, not correctness or VRChat build retention']}
put(root/'extension-0213-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.12' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
