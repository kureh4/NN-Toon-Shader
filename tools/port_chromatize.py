from pathlib import Path
import json,re,hashlib,zipfile,subprocess
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
version='0.2.0-alpha.2'
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def change(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a));put(p,s.replace(a,b))
manifest=json.loads(read(pkg/'package.json'))
assert manifest['version']=='0.2.0-alpha.1'
# Add a neutral-by-default property to shader families, including hidden passes.
count=0
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p)
    if not re.search(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*_MainTex\s*\(',s):continue
    assert '_NNPoiChromatize' not in s,p
    m=re.search(r'\bProperties\s*\{',s)
    assert m,p
    put(p,s[:m.end()]+'\n        _NNPoiChromatize ("Poiyomi OKLab Chromatize", Range(-1,10)) = 0\n'+s[m.end():])
    count+=1
assert count>=40,count
inc=pkg/'Shader/Includes'
# Do not affect Lite, Gem, FakeShadow, or the original texture baker.
guard='!defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)'
change(inc/'lil_common_input.hlsl','#if defined(LIL_CUSTOM_PROPERTIES)', '#if '+guard+'\n    float _NNPoiChromatize;\n#endif\n\n#if defined(LIL_CUSTOM_PROPERTIES)')
frag=inc/'lil_common_frag.hlsl'
anchor='#if !defined(OVERRIDE_MAIN)'
s=read(frag)
assert s.count(anchor)==1
s=s.replace(anchor,'#if '+guard+'\n    #include "NNPoiChromatize.hlsl"\n    #define NN_POI_MAIN_CHROMATIZE fd.col.rgb = NNPoiChromatizeMain(fd.col.rgb, _NNPoiChromatize);\n#else\n    #define NN_POI_MAIN_CHROMATIZE\n#endif\n\n'+anchor)
a='        fd.col *= _Color;'
assert s.count(a)>=1
# Only change OVERRIDE_MAIN, not other uses of the same expression.
a='        LIL_APPLY_MAIN_TONECORRECTION \\\n        fd.col *= _Color;'
assert s.count(a)==1
s=s.replace(a,a+' \\\n        NN_POI_MAIN_CHROMATIZE')
put(frag,s)
put(inc/'NNPoiChromatize.hlsl',read(root/'tools/NNPoiChromatize.hlsl'))
put(inc/'NNPoiChromatize.hlsl.meta','fileFormatVersion: 2\nguid: 9f30e20d247e4bc9b48d6fd33cd82c73\nShaderIncludeImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
# Reuse the native MaterialEditor property field inside the existing main color block.
ui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
a='                                    DrawMainAdjustSettings(material);'
s=read(ui);assert s.count(a)==1
s=s.replace(a,a+'''
                                    if(material.HasProperty("_NNPoiChromatize"))
                                    {
                                        var nnChroma = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiChromatize");
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(nnChroma, "Poiyomi / OKLab 色度補正");
                                        if(nnChroma.hasMixedValue || nnChroma.floatValue != 0)
                                            EditorGUILayout.HelpBox("追加の色度補正は描画時に適用されます。lilToon標準の焼き込みには含まれません。", MessageType.Info);
                                    }''')
put(ui,s)
# Preserve exact source notices.
lic=pkg/'LICENSES';lic.mkdir(exist_ok=True)
put(lic/'Poiyomi-MIT.txt',read(root/'tools/Poiyomi-MIT.txt'))
for p in [lic,lic/'Poiyomi-MIT.txt']:
    meta=Path(str(p)+'.meta')
    guid=hashlib.sha256(('NN-lil-foundation-'+p.relative_to(pkg).as_posix()).encode()).hexdigest()[:32]
    if p.is_dir():put(meta,'fileFormatVersion: 2\nguid: '+guid+'\nfolderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
    else:put(meta,'fileFormatVersion: 2\nguid: '+guid+'\nTextScriptImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n')
manifest['version']=version
manifest['description']='Test candidate: lilToon 2.4.1 foundation plus first Poiyomi OKLab chromatize port. Unity validation pending.'
put(pkg/'package.json',json.dumps(manifest,ensure_ascii=False,indent=2)+'\n')
p=pkg/'Editor/NNUpdateNotice.cs';put(p,read(p).replace('0.2.0-alpha.1',version))
# Verify existing shader properties and names are preserved against parent.
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
for p in (pkg/'Shader').rglob('*.shader'):
    rel=p.relative_to(root).as_posix()
    before=subprocess.check_output(['git','show','HEAD:'+rel]).decode('utf-8-sig')
    after=read(p)
    assert props(before)<=props(after),rel
    assert re.search(r'\bShader\s+"([^"]+)"',before).group(1)==re.search(r'\bShader\s+"([^"]+)"',after).group(1),rel
    if after!=before:assert props(after)-props(before)=={'_NNPoiChromatize'},rel
assert 'if (amount == 0.0) return rgb;' in read(inc/'NNPoiChromatize.hlsl')
assert read(frag).count('NN_POI_MAIN_CHROMATIZE')==3
# Candidate stays off main/VCC listing. Provide a downloadable archive for manual isolated testing.
out=root/'test-builds'/('NN-Toon-Shader-'+version+'.zip')
out.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED,compresslevel=9) as z:
    for p in sorted(pkg.rglob('*')):
        if p.is_file():z.write(p,p.relative_to(pkg).as_posix())
with zipfile.ZipFile(out) as z:
    assert z.testzip() is None
    assert json.loads(z.read('package.json'))==manifest
    for p in pkg.rglob('*'):
        if p.is_file():assert z.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'base':'lilToon 2.4.1','poi_port':'OKLab Chromatize','shader_property_additions':count,'original_shader_properties_preserved':True,'zip_sha256':hashlib.sha256(out.read_bytes()).hexdigest(),'unity_compile_tested':False,'render_tested':False,'vcc_published':False,'limits':['No Lite/Gem/FakeShadow or baker integration','Only the first Poiyomi feature; remaining features not ported']}
put(root/'extension-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
print(json.dumps(report,indent=2))
