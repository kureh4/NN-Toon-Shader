from pathlib import Path
import json, re, subprocess, zipfile, hashlib
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
old='8f19180eb5fc115f282a062c34d40fc55d5bcba7'
new='0.2.0-alpha.4'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
# Restore the exact old shader, its GUID, dependencies, and UI; keep new assembly.
paths=git('ls-tree','-r','--name-only',old,'package').decode().splitlines()
selected=[p for p in paths if p=='package/Shaders.meta' or p.startswith('package/Shaders/') or p.startswith('package/Editor/LilUI/') or p=='package/Editor/LilUI.meta' or re.match(r'package/Editor/(LilInspectorGUI\.cs|NNToonAlpha\.cs|NNToonLilInspector\.cs|NNToonSchema\.json)(\.meta)?$',p) or (p.startswith('package/LICENSES/') and not (root/p).exists()) or p in ['package/LICENSE.md','package/LICENSE.md.meta']]
assert 'package/Shaders/NNToon.shader' in selected
for rel in selected:
    p=root/rel
    assert not p.exists(),rel
    p.parent.mkdir(parents=True,exist_ok=True)
    p.write_bytes(git('show',old+':'+rel))
# Legacy source uses its original shader name and editor namespace.
p=pkg/'Editor/NNToonLilInspector.cs'
s=p.read_text(encoding='utf-8')
s=s.replace('NN - Toon Shader  v0.1.5-alpha.1','NN - Toon Shader (Legacy 0.1.5)')
anchor='EditorGUILayout.LabelField("NN - Toon Shader (Legacy 0.1.5)",LilInspectorGUI.boldLabel);'
assert anchor in s
s=s.replace(anchor,anchor+'\n        NNUpdateNotice.Draw(Japanese);')
p.write_text(s,encoding='utf-8')
# Verify no duplicated asset identities and that all shader files and metas from
# both generations remain intact (including original default textures).
guids={}
for p in pkg.rglob('*.meta'):
    s=p.read_text(encoding='utf-8-sig')
    match=re.search(r'(?m)^guid:\s*([a-f0-9]{32})\s*$',s)
    if match:
        g=match.group(1)
        assert g not in guids,(p,guids.get(g))
        guids[g]=p
for rel in selected:
    if rel=='package/Editor/NNToonLilInspector.cs':continue
    assert (root/rel).read_bytes()==git('show',old+':'+rel),rel
for rel in git('ls-tree','-r','--name-only','HEAD','package/Shader').decode().splitlines():
    assert (root/rel).read_bytes()==git('show','HEAD:'+rel),rel
names={}
for p in pkg.rglob('*.shader'):
    s=p.read_text(encoding='utf-8-sig')
    n=re.search(r'\bShader\s+"([^"]+)"',s).group(1)
    assert n not in names,n
    names[n]=p
assert 'NN/Toon Shader' in names and 'NN/NNToon Shader' in names
assert len(names)==66,len(names)
assert guids['97d547cc6363a5de5fc9f4ec22f89c3b']==pkg/'Shaders/NNToon.shader.meta'
m=json.loads((pkg/'package.json').read_text())
assert m['version']==new
subprocess.run(['python3',str(root/'build_vpm.py')],check=True,cwd=root)
z=root/'docs/packages'/f"{m['name']}-{new}.zip"
idx=json.loads((root/'docs/index.json').read_text())['packages'][m['name']]['versions']
assert '0.1.5-alpha.1' in idx and '0.2.0-alpha.3' in idx and new in idx
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[new]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':new,'shader_count':len(names),'legacy_restored_files':len(selected),'legacy_guid':'97d547cc6363a5de5fc9f4ec22f89c3b','legacy_shader_preserved':True,'new_shader_files_unchanged':True,'duplicate_guids':False,'unity_tested':False}
(root/'legacy-preservation-report.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
