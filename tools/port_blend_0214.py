from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='c60589e1220b22ddddf26cdffab7d9c44baa4f60'
version='0.2.0-alpha.14'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Poiyomi 10.0.31, v10.0.31 tree 0cfa2e72eecc73244e788b30e5e94761ee1bb066.
# Source blob 3f8144204f1620d75d8f913858f318d43b1cae86, customBlend/ RGBABlendColor.
# Keep existing integer mode IDs and the existing alpha adapter.
added=set()
changed=[]
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p)
    if '_NNPoiRGBAEnabled' not in props(s):continue
    # Unity's built-in enum drawer has an argument-count limit.
    # The Inspector uses a nine-option popup instead.
    old='[Enum(Normal,0,Darken,1,Multiply,2,Screen,6)] '
    assert s.count(old)==4,p
    s=s.replace(old,'')
    put(p,s);changed.append(p.relative_to(root).as_posix())
assert len(changed)==44
inc=pkg/'Shader/Includes'
frag=inc/'NNPoiChromatize.hlsl'
edit(frag,'''// Poiyomi RGBABlendColor albedo part, adapted to lilToon. Four supported
// customBlend modes retain the original equations. Emission, normals, PBR,
// per-channel textures and global mask routing are not part of this port.''','''// Poiyomi Toon v10.0.31, RGBABlendColor and customBlend (MIT).
// All nine discrete RGB modes, adapted to lilToon. Existing IDs and outer
// mask * color alpha lerp are preserved. No fractional mode interpolation.
// Poiyomi source blob: 3f8144204f1620d75d8f913858f318d43b1cae86.
float NNPoiOverlayComponent(float b, float c)
{
    return b < 0.5 ? (2.0 * b * c) : (1.0 - 2.0 * (1.0 - b) * (1.0 - c));
}''')
edit(frag,'''    else if (mode == 6.0) mixed = 1.0 - (1.0 - baseColor) * (1.0 - color.rgb);''','''    else if (mode == 5.0) mixed = max(baseColor, color.rgb);
    else if (mode == 6.0) mixed = 1.0 - (1.0 - baseColor) * (1.0 - color.rgb);
    else if (mode == 7.0) mixed = max(baseColor - color.rgb, 0.0);
    else if (mode == 8.0) mixed = baseColor + color.rgb;
    else if (mode == 9.0) mixed = float3(NNPoiOverlayComponent(baseColor.r, color.r), NNPoiOverlayComponent(baseColor.g, color.g), NNPoiOverlayComponent(baseColor.b, color.b));
    else if (mode == 20.0) mixed = baseColor + baseColor * color.rgb;''')
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
edit(gui,'''                                                m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend"), channel+" 合成方式");''','''                                                var blendProperty = MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiRGBA"+channel+"Blend");
                                                var blendNames = new[]{"Normal / 通常", "Darken / 比較（暗）", "Multiply / 乗算", "Lighten / 比較（明）", "Screen / スクリーン", "Subtract / 減算", "Add / 加算", "Overlay / オーバーレイ", "Mixed / 混合"};
                                                var blendValues = new[]{0,1,2,5,6,7,8,9,20};
                                                int selectedBlend = System.Array.IndexOf(blendValues, (int)blendProperty.floatValue);
                                                bool oldMixed = EditorGUI.showMixedValue;
                                                EditorGUI.showMixedValue = blendProperty.hasMixedValue;
                                                EditorGUI.BeginChangeCheck();
                                                int nextBlend = EditorGUILayout.Popup(channel+" 合成方式", selectedBlend, blendNames);
                                                if(EditorGUI.EndChangeCheck() && nextBlend >= 0 && nextBlend < blendValues.Length)
                                                {
                                                    m_MaterialEditor.RegisterPropertyChangeUndo(channel+" 合成方式");
                                                    blendProperty.floatValue = blendValues[nextBlend];
                                                }
                                                EditorGUI.showMixedValue = oldMixed;''')
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.13"','validatorVersion="0.2.0-alpha.14"')
edit(v,'foreach(int mode in new[]{0,1,2,6})','foreach(int mode in new[]{0,1,2,5,6,7,8,9,20})')
# Numeric reference smoke checks: verify exact discrete formulas, including HDR Add and Mixed.
def reference(b,c,mode):
    return {0:c,1:min(b,c),2:b*c,5:max(b,c),6:1-(1-b)*(1-c),7:max(b-c,0),8:b+c,9:2*b*c if b<.5 else 1-2*(1-b)*(1-c),20:b+b*c}[mode]
expected={0:.8,1:.3,2:.24,5:.8,6:.86,7:0,8:1.1,9:.48,20:.54}
for mode,want in expected.items():assert abs(reference(.3,.8,mode)-want)<1e-7
assert abs(reference(.8,.3,9)-.72)<1e-7
# Existing four formula branches are unchanged; numeric oracle is not a GPU test.
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.13'
m['version']=version;m['url']=m['url'].replace('alpha.13','alpha.14');m['description']='lilToon-first NN shader with all nine discrete Poiyomi RGBA color blend modes; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.13"','"0.2.0-alpha.14"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.13</h2>','<h2>0.2.0-alpha.14</h2><p>RGBA色合成を9種類に拡張。Lighten(5)、Subtract(7)、Add(8)、Overlay(9)、Mixed(20)を追加。既存4モードの番号と計算式は保持。20種類の追加描画検査。Unity実機未検証。</p><h2>0.2.0-alpha.13</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/NNPoiChromatize.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==added,rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'blend_mode_ids':[0,1,2,5,6,7,8,9,20],'poiyomi_source_blob':'3f8144204f1620d75d8f913858f318d43b1cae86','all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Nine discrete modes adapted from Poiyomi v10.0.31; fractional IDs not interpolated','Existing alpha adapter and pass coverage unchanged','20 additional probes detect changes, not correctness or VRChat build retention']}
put(root/'extension-0214-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.13' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
