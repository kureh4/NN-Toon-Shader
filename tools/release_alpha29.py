from pathlib import Path
import subprocess, json, re, hashlib, zipfile
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='f76e95b0f2e11ae59e5d01ba6a4bc190df5d83ca'
version='0.2.0-alpha.29'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
old_index=json.loads(read(root/'docs/index.json'))
old_versions=old_index['packages']['jp.nekoneko.nntoon']['versions'].copy()
assert version not in old_versions and '0.2.0-alpha.28' in old_versions
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel
    assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel.endswith('.meta'):assert before==p.read_bytes(),rel
    if rel=='package/Shader/Includes/lil_common_input.hlsl':
        assert read(p).replace("        #if defined(NN_RGBA_NORMAL_ARRAY_PILOT)\n            TEXTURE2D_ARRAY(_NNPoiRGBANormalArray);\n        #else\n            TEXTURE2D(_NNPoiRGBARNormalMap);\n            TEXTURE2D(_NNPoiRGBAGNormalMap);\n            TEXTURE2D(_NNPoiRGBABNormalMap);\n            TEXTURE2D(_NNPoiRGBAANormalMap);\n        #endif","        TEXTURE2D(_NNPoiRGBARNormalMap);\n        TEXTURE2D(_NNPoiRGBAGNormalMap);\n        TEXTURE2D(_NNPoiRGBABNormalMap);\n        TEXTURE2D(_NNPoiRGBAANormalMap);")==before.decode('utf-8-sig'),rel
    elif rel=='package/Shader/Includes/lil_pass_forward_normal.hlsl':
        restored=read(p).replace("                    #if defined(NN_RGBA_NORMAL_ARRAY_PILOT)\n                        #define NN_RGBA_NORMAL_SAMPLE(tex, uv, slice) LIL_SAMPLE_2D_ARRAY(_NNPoiRGBANormalArray, sampler_MainTex, uv, slice)\n                    #else\n                        #define NN_RGBA_NORMAL_SAMPLE(tex, uv, slice) LIL_SAMPLE_2D(tex, sampler_MainTex, uv)\n                    #endif\n",'').replace("                    #undef NN_RGBA_NORMAL_SAMPLE\n",'')
        restored=restored.replace("NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBARNormalMap, fd.uvMain, 0)","LIL_SAMPLE_2D(_NNPoiRGBARNormalMap, sampler_MainTex, fd.uvMain)")
        restored=restored.replace("NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBAGNormalMap, fd.uvMain, 1)","LIL_SAMPLE_2D(_NNPoiRGBAGNormalMap, sampler_MainTex, fd.uvMain)")
        restored=restored.replace("NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBABNormalMap, fd.uvMain, 2)","LIL_SAMPLE_2D(_NNPoiRGBABNormalMap, sampler_MainTex, fd.uvMain)")
        restored=restored.replace("NN_RGBA_NORMAL_SAMPLE(_NNPoiRGBAANormalMap, fd.uvMain, 3)","LIL_SAMPLE_2D(_NNPoiRGBAANormalMap, sampler_MainTex, fd.uvMain)")
        assert restored==before.decode('utf-8-sig'),rel
    elif rel.endswith(('.hlsl','.cginc')):assert p.read_bytes()==before,rel
    if rel.endswith('.shader'):
        if rel=='package/Shader/lts_rgba_array_pilot.shader':
            assert read(p).replace('    CustomEditor "NekoNeko.NNToon.NNGlobalMaskArrayInspector"','    // Isolated GPU validation shader; no production conversion or Inspector integration.')==before.decode('utf-8-sig'),rel
        else:assert p.read_bytes()==before,rel
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
assert len(list(pkg.rglob('*.shader')))==72
for p in [* (pkg/'Editor').glob('NN*.meta'),* (pkg/'Shader').glob('*array_pilot.shader.meta')]:
    assert re.search(r'(?m)^guid: [a-f0-9]{32}$',read(p)),p
m=json.loads(read(pkg/'package.json'))
assert m['version']=='0.2.0-alpha.28'
m['version']=version
m['description']='Unity validation: shared Global Mask and RGBA albedo array asset generation, isolated normal array pilot, 30 asset and 29 draw tests.'
m['url']=m['url'].replace('alpha.28','alpha.29')
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
notice=pkg/'Editor/NNUpdateNotice.cs'
s=read(notice);assert '"0.2.0-alpha.28"' in s
put(notice,s.replace('"0.2.0-alpha.28"','"0.2.0-alpha.29"'))
cl=root/'docs/changelog.html'
s=read(cl);assert '<h2>0.2.0-alpha.28</h2>' in s
put(cl,s.replace('<h2>0.2.0-alpha.28</h2>','<h2>0.2.0-alpha.29</h2><p>Global Mask・RGBAカラーの共通配列生成、保存・管理、独立Opaqueノーマル配列試験版、30項目の生成検証と29項目の描画検証を追加。元アセットと旧版を保持。ノーマル配列アセット生成、GPU実測、VRChatビルドは未対応・未検証。</p><h2>0.2.0-alpha.28</h2>',1))
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert all(idx[k]==v for k,v in old_versions.items())
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':version,'shader_count':72,'existing_shader_files_unchanged_except_albedo_pilot_custom_editor':True,'global_mask_draw_prior_user_pass':44,'global_mask_asset_prior_user_pass':20,'rgba_array_prior_user_pass':60,'array_asset_expected_checks':30,'normal_draw_expected_checks':29,'old_hlsl_paths_preserved':True,'array_pilot_only':True,'unity_tested':False,'old_versions_preserved':True,'existing_shader_names_properties_and_meta_preserved':True,'zip_verified':True,'zipSHA256':idx[version]['zipSHA256']}
put(root/'extension-0229-report.json',json.dumps(report,indent=2)+'\n')
print(json.dumps(report))
