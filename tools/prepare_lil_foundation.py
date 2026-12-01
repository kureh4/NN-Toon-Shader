"""Build a draft lilToon-first NN foundation. Never publishes to the VPM listing."""
from pathlib import Path
import json, re, hashlib, shutil, subprocess, sys

ROOT=Path(__file__).resolve().parents[1]
UP=ROOT/'.upstream-lil'
SRC=UP/'Assets/lilToon'
DST=ROOT/'package'
PIN='e698a2f791bd28dd1aabf227c74f14bedeca3587'
VERSION='0.2.0-alpha.1'
assert subprocess.check_output(['git','-C',str(UP),'rev-parse','HEAD'],text=True).strip()==PIN
assert json.loads((SRC/'package.json').read_text())['version']=='2.4.1'
assert json.loads((DST/'package.json').read_text())['version']=='0.1.5-alpha.1'
notice=(DST/'Editor/NNUpdateNotice.cs').read_text(encoding='utf-8')
notice_meta=(DST/'Editor/NNUpdateNotice.cs.meta').read_bytes()
old_manifest=json.loads((DST/'package.json').read_text())
files=[p for p in SRC.rglob('*') if p.is_file()]
# Remap all asset GUIDs, including internal references in YAML and C# constants.
guids={}
for p in files:
    if p.suffix=='.meta':
        raw=p.read_text(encoding='utf-8-sig')
        m=re.search(r'(?m)^guid:\s*([0-9a-f]{32})\s*$',raw)
        assert m, p
        g=m.group(1)
        guids[g]=hashlib.sha256(('jp.nekoneko.nntoon/lil-foundation/2.4.1/'+g).encode()).hexdigest()[:32]
assert len(set(guids.values()))==len(guids)
assert not set(guids).intersection(guids.values())
guid_re=re.compile(r'(?<![0-9a-f])(?:'+'|'.join(guids)+r')(?![0-9a-f])')
# Actual shader names: preserve rendering-mode suffixes used by the upstream Inspector.
shaders={}
def name_for(s):
    if s=='lilToon':return 'NN/NNToon Shader'
    return s.replace('lilToon','NNToon').replace('_lil/','NN/').replace('Hidden/ltspass','Hidden/NNToon_ltspass').replace('Hidden/ltsother','Hidden/NNToon_ltsother').replace('Hidden/lts_pass','Hidden/NNToon_lts_pass')
for p in SRC.rglob('*.shader'):
    m=re.search(r'\bShader\s+"([^"]+)"',p.read_text(encoding='utf-8-sig'))
    assert m,p
    shaders[m.group(1)]=name_for(m.group(1))
assert all(k!=v for k,v in shaders.items())
assert len(set(shaders.values()))==len(shaders)
# Unity ShaderLab discovers drawers by short class names; isolate both sides.
drawer_file=SRC/'Editor/lilToonPropertyDrawer.cs'
drawers=re.findall(r'\bclass\s+(\w+)\s*:\s*MaterialPropertyDrawer\b',drawer_file.read_text(encoding='utf-8-sig'))
assert len(drawers)>20
drawer_names={x:'NN'+x for x in drawers}
drawer_attrs={x.removesuffix('Drawer'):'NN'+x.removesuffix('Drawer') for x in drawers}
drawer_re=re.compile(r'\b(?:'+'|'.join(map(re.escape,drawer_names))+r')\b')
attr_re=re.compile(r'(\[\s*)('+'|'.join(map(re.escape,drawer_attrs))+r')(?=\s*[\](])')
# Do not modify upstream attribution or documentation. Remap meta references.
text_ext={'.cs','.shader','.hlsl','.cginc','.lilblock','.lilinternal','.lilcontainer','.asmdef','.asmref','.asset','.prefab','.meta','.txt','.po','.json'}
def convert(s,rel):
    s=guid_re.sub(lambda m:guids[m.group(0)],s)
    if rel.suffix=='.meta':
        return s.replace('lilToon.Editor','NNToon.Editor').replace('lilToon.lilToon','NNToon.NNToon')
    # Keep source URLs and source attribution. Disable the upstream startup version check
    # separately; the NN module owns version notifications.
    urls=[]
    def protect(m):
        urls.append(m.group(0));return '@@NNURL'+str(len(urls)-1)+'@@'
    s=re.sub(r'https?://[^\s"<>]+',protect,s)
    s=s.replace('jp.lilxyzw.liltoon','jp.nekoneko.nntoon').replace('Assets/lilToon','Packages/jp.nekoneko.nntoon')
    s=s.replace('lilToon','NNToon').replace('_lil/','NN/')
    s=s.replace('_NNToonVersion','_lilToonVersion')
    s=s.replace('Hidden/ltspass','Hidden/NNToon_ltspass').replace('Hidden/ltsother','Hidden/NNToon_ltsother').replace('Hidden/lts_pass','Hidden/NNToon_lts_pass')
    s=s.replace('Shader "NNToon"','Shader "NN/NNToon Shader"').replace('Shader.Find("NNToon")','Shader.Find("NN/NNToon Shader")')
    s=s.replace('"lts_pass"','"NNToon_lts_pass"')
    s=s.replace('lilcontainer','nncontainer')
    s=s.replace('Window/NN/','ねこねこツール/NN - Toon Shader/').replace('Assets/NN/','Assets/NN - Toon Shader/')
    if rel.suffix=='.cs':
        s=drawer_re.sub(lambda m:drawer_names[m.group(0)],s)
    else:
        s=attr_re.sub(lambda m:m.group(1)+drawer_attrs[m.group(2)],s)
    for i,u in enumerate(urls):s=s.replace('@@NNURL'+str(i)+'@@',u)
    return s
# Make a working tree in a temporary sibling, then replace ONLY the draft branch package.
out=ROOT/'_nn_foundation_tmp'
assert not out.exists()
out.mkdir()
def renamed(rel):
    return Path(*[part.replace('lilToon','NNToon').replace('.lilcontainer','.nncontainer') for part in rel.parts])
for src in files:
    rel=src.relative_to(SRC)
    dst=out/renamed(rel)
    dst.parent.mkdir(parents=True,exist_ok=True)
    if src.suffix in text_ext and src.name not in ('LICENSE','Third Party Notices.md'):
        s=src.read_text(encoding='utf-8-sig')
        dst.write_text(convert(s,rel),encoding='utf-8')
    else:shutil.copy2(src,dst)

# Preserve exact upstream material property names. Do not replace any source features with UI stubs.
def props(s):
    return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
for src in SRC.rglob('*.shader'):
    dst=out/renamed(src.relative_to(SRC))
    assert props(src.read_text(encoding='utf-8-sig'))==props(dst.read_text(encoding='utf-8')),src
    assert re.search(r'\bShader\s+"([^"]+)"',dst.read_text()).group(1)==shaders[re.search(r'\bShader\s+"([^"]+)"',src.read_text(encoding='utf-8-sig')).group(1)],src
# Keep original source version for internal material migrations; NN package semver is separate.
p=out/'Editor/lilConstants.cs'
s=p.read_text()
assert 'public static string currentVersionName = Version.version;' in s
p.write_text(s.replace('public static string currentVersionName = Version.version;','public static string currentVersionName = "2.4.1";'),encoding='utf-8')
p=out/'Editor/lilStartup.cs'
s=p.read_text()
assert 'CoroutineHandler.StartStaticCoroutine(GetLatestVersionInfo());' in s
p.write_text(s.replace('CoroutineHandler.StartStaticCoroutine(GetLatestVersionInfo());','// NNUpdateNotice checks the official feeds instead.'),encoding='utf-8')
p=out/'Editor/lilInspector/lilInspector.cs'
s=p.read_text()
anchor='            DrawHelpPages();'
assert s.count(anchor)==1
p.write_text(s.replace(anchor,anchor+'\n            global::NekoNeko.NNToon.NNUpdateNotice.Draw(EditorPrefs.GetBool("NNToon.UI.Japanese",true));'),encoding='utf-8')
# The notification module is editor-only; no Poiyomi or original lilToon package dependency.
(out/'Editor/NNUpdateNotice.cs').write_text(notice.replace('0.1.5-alpha.1',VERSION),encoding='utf-8')
(out/'Editor/NNUpdateNotice.cs.meta').write_bytes(notice_meta)
manifest={
    'name':old_manifest['name'],'displayName':'NN - Toon Shader (Foundation Alpha)',
    'version':VERSION,'unity':'2022.3',
    'description':'Development candidate: independent lilToon 2.4.1 foundation. Poiyomi features and Unity validation are pending.',
    'author':old_manifest['author'],'license':'MIT','vpmDependencies':{},
    'documentationUrl':'https://github.com/kureh4/NN-Toon-Shader'
}
(out/'package.json').write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
# Check all internal shader manager lookups and UsePass references refer to actual renamed shaders.
new_names=set(shaders.values())
manager=(out/'Editor/lilShaderManager.cs').read_text()
for name in re.findall(r'Shader\.Find\("([^"]+)"\)',manager):
    if name.startswith(('NN/','Hidden/NNToon')):assert name in new_names,name
for p in out.rglob('*.shader'):
    for name in re.findall(r'UsePass\s+"([^"]+)"',p.read_text()):
        if name.startswith(('NN/','Hidden/NNToon')):assert name.rsplit('/',1)[0] in new_names,(p,name)
assert (out/'LICENSE').read_bytes()==(SRC/'LICENSE').read_bytes()
assert (out/'Third Party Notices.md').read_bytes()==(SRC/'Third Party Notices.md').read_bytes()
# Keep report outside package. No release ZIP or index entry is created.
report={'upstream_commit':PIN,'upstream_version':'2.4.1','candidate_version':VERSION,'source_files':len(files),'shader_count':len(shaders),'remapped_asset_guids':len(guids),'renamed_drawer_classes':len(drawers),'original_shader_property_sets_preserved':True,'unity_compile_tested':False,'render_tested':False,'coexistence_tested':False,'poi_features_integrated':False,'vcc_published':False,'shader_names':shaders}
(ROOT/'foundation-report.json').write_text(json.dumps(report,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
shutil.rmtree(DST)
out.rename(DST)
print(json.dumps(report,ensure_ascii=False,indent=2))
