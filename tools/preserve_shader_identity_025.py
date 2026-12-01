from pathlib import Path
import json, re, subprocess, zipfile, hashlib
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='cf15f941cbe3c054efbc4e65790b05f3949ffda7'
def git(*args): return subprocess.check_output(['git',*args],cwd=root)
legacy=pkg/'Shaders/NNToon.shader'
original=legacy.read_bytes()
old=b'Shader "NN/Toon Shader"'
new=b'Shader "Hidden/NN/Legacy/Toon Shader"'
assert original.count(old)==1
legacy.write_bytes(original.replace(old,new,1))
# All prior shader assets, include files, resource files and asset metadata stay in place.
# Only the legacy ShaderLab declaration may differ; the new foundation is byte-identical.
paths=git('ls-tree','-r','--name-only',base,'package/Shader','package/Shaders').decode().splitlines()
for rel in paths:
    current=(root/rel).read_bytes()
    previous=git('show',base+':'+rel)
    assert current==(previous.replace(old,new,1) if rel=='package/Shaders/NNToon.shader' else previous),rel
for rel,guid in [('Shader/lts.shader.meta','85bbe0cf0d35f139d741541a9fba126d'),('Shaders/NNToon.shader.meta','97d547cc6363a5de5fc9f4ec22f89c3b')]:
    assert 'guid: '+guid in (pkg/rel).read_text(),rel
names=[]
for p in pkg.rglob('*.shader'):
    names.append(re.search(r'\bShader\s+"([^"]+)"',p.read_text(encoding='utf-8-sig')).group(1))
assert len(names)==len(set(names))==66
assert 'NN/NNToon Shader' in names and 'NN/Toon Shader' not in names
assert 'Hidden/NN/Legacy/Toon Shader' in names
assert 'ShaderName="Hidden/NN/Legacy/Toon Shader"' in (pkg/'Editor/NNToonAlpha.cs').read_text()
# No existing Unity asset .meta changed, and no project materials are edited.
all_meta=git('ls-tree','-r','--name-only',base,'package').decode().splitlines()
for rel in all_meta:
    if rel.endswith('.meta'): assert (root/rel).read_bytes()==git('show',base+':'+rel),rel
m=json.loads((pkg/'package.json').read_text())
assert m['version']=='0.2.0-alpha.5'
subprocess.run(['python3',str(root/'build_vpm.py')],check=True,cwd=root)
z=root/'docs/packages'/f"{m['name']}-{m['version']}.zip"
idx=json.loads((root/'docs/index.json').read_text())['packages'][m['name']]['versions']
assert '0.2.0-alpha.4' in idx and m['version'] in idx
assert hashlib.sha256(z.read_bytes()).hexdigest()==idx[m['version']]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
report={'version':m['version'],'primary_shader':'NN/NNToon Shader','primary_guid':'85bbe0cf0d35f139d741541a9fba126d','legacy_shader':'Hidden/NN/Legacy/Toon Shader','legacy_guid':'97d547cc6363a5de5fc9f4ec22f89c3b','shader_count':len(names),'previous_shader_files_preserved':True,'all_previous_meta_files_unchanged':True,'primary_shader_source_unchanged':True,'material_migration_performed':False,'unity_tested':False}
(root/'shader-identity-report.json').write_text(json.dumps(report,indent=2)+'\n')
print(json.dumps(report,indent=2))
