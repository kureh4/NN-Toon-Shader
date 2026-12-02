from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='acc07a1b270cab19580e6497cb4caec58449ab3e'
version='0.2.0-alpha.28'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.27' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel=='package/Shader/Includes/lil_common_input.hlsl':
        assert read(p).replace("        #if defined(NN_RGBA_ALBEDO_ARRAY_PILOT)\n            TEXTURE2D_ARRAY(_NNPoiRGBAAlbedoArray);\n        #else\n            TEXTURE2D(_NNPoiRGBARAlbedoTex);\n            TEXTURE2D(_NNPoiRGBAGAlbedoTex);\n            TEXTURE2D(_NNPoiRGBABAlbedoTex);\n            TEXTURE2D(_NNPoiRGBAAAlbedoTex);\n        #endif","        TEXTURE2D(_NNPoiRGBARAlbedoTex);\n        TEXTURE2D(_NNPoiRGBAGAlbedoTex);\n        TEXTURE2D(_NNPoiRGBABAlbedoTex);\n        TEXTURE2D(_NNPoiRGBAAAlbedoTex);")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_common_frag.hlsl':
        restored=read(p).replace("        #if defined(NN_RGBA_ALBEDO_ARRAY_PILOT)\n            // Same tint/alpha equation and sampler, different resource binding only.\n            #define NN_RGBA_ALBEDO_TINT(tint, mask, tex, st, weight, uv, slice) \\\n                if (_NNPoiRGBATextureEnabled > 0.5 && (weight) > 0.0 && (mask) > 0.0 && (tint).a > 0.0) { \\\n                    float4 nnSharedLayer = LIL_SAMPLE_2D_ARRAY(_NNPoiRGBAAlbedoArray, sampler_MainTex, (uv) * (st).xy + (st).zw, slice); \\\n                    tint *= lerp(float4(1,1,1,1), nnSharedLayer, saturate(weight)); \\\n                }\n        #else\n            #define NN_RGBA_ALBEDO_TINT(tint, mask, tex, st, weight, uv, slice) NN_POI_LAYER_TINT(tint, mask, tex, st, weight, uv)\n        #endif\n",'')
        restored=restored.replace("NN_RGBA_ALBEDO_TINT(nnTintR, nnPoiMask.r, _NNPoiRGBARAlbedoTex, _NNPoiRGBARAlbedoTex_ST, _NNPoiRGBARTextureWeight, fd.uvMain, 0)","NN_POI_LAYER_TINT(nnTintR, nnPoiMask.r, _NNPoiRGBARAlbedoTex, _NNPoiRGBARAlbedoTex_ST, _NNPoiRGBARTextureWeight, fd.uvMain)")
        restored=restored.replace("NN_RGBA_ALBEDO_TINT(nnTintG, nnPoiMask.g, _NNPoiRGBAGAlbedoTex, _NNPoiRGBAGAlbedoTex_ST, _NNPoiRGBAGTextureWeight, fd.uvMain, 1)","NN_POI_LAYER_TINT(nnTintG, nnPoiMask.g, _NNPoiRGBAGAlbedoTex, _NNPoiRGBAGAlbedoTex_ST, _NNPoiRGBAGTextureWeight, fd.uvMain)")
        restored=restored.replace("NN_RGBA_ALBEDO_TINT(nnTintB, nnPoiMask.b, _NNPoiRGBABAlbedoTex, _NNPoiRGBABAlbedoTex_ST, _NNPoiRGBABTextureWeight, fd.uvMain, 2)","NN_POI_LAYER_TINT(nnTintB, nnPoiMask.b, _NNPoiRGBABAlbedoTex, _NNPoiRGBABAlbedoTex_ST, _NNPoiRGBABTextureWeight, fd.uvMain)")
        restored=restored.replace("NN_RGBA_ALBEDO_TINT(nnTintA, nnPoiMask.a, _NNPoiRGBAAAlbedoTex, _NNPoiRGBAAAlbedoTex_ST, _NNPoiRGBAATextureWeight, fd.uvMain, 3)","NN_POI_LAYER_TINT(nnTintA, nnPoiMask.a, _NNPoiRGBAAAlbedoTex, _NNPoiRGBAAAlbedoTex_ST, _NNPoiRGBAATextureWeight, fd.uvMain)")
        assert restored==before.decode('utf-8-sig'),rel
    elif rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==70
for p in [* (pkg/'Editor').glob('NN*.meta'),* (pkg/'Shader').glob('*array_pilot.shader.meta')]:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.27'
m['version']=version
m['description']='Unity validation: isolated RGBA albedo array pilot with Global Mask array, and 60 draw tests. Existing rendering paths preserved.'
m['url']=m['url'].replace('alpha.27','alpha.28')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.27"' in s
put(notice,s.replace('"0.2.0-alpha.27"','"0.2.0-alpha.28"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.27</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.27</h2>','<h2>0.2.0-alpha.28</h2><p>RGBAカラー4枚を1つの配列に集約する独立Opaque試験版と60項目の描画検証を追加。既存シェーダー・通常描画経路・旧版を保持。RGBA配列生成機能、Unity描画、GPU実測、VRChatビルドは未検証。</p><h2>0.2.0-alpha.27</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':70,'existing_shader_files_byte_identical':True,'global_mask_draw_prior_user_pass':44,'global_mask_asset_prior_user_pass':20,'rgba_array_expected_checks':60,'old_hlsl_paths_preserved':True,'array_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0228-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
