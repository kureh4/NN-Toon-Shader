from pathlib import Path
import subprocess,json,zipfile,hashlib,re
root=Path(__file__).resolve().parents[1]
pkg=root/'package'
base='f9cc07f64ce7eebb90d9db199d2505356ef11faa'
version='0.2.0-alpha.17'
def git(*args):return subprocess.check_output(['git',*args],cwd=root)
def read(p):return p.read_text(encoding='utf-8-sig')
def put(p,s):p.write_text(s,encoding='utf-8')
def edit(p,a,b):
    s=read(p);assert s.count(a)==1,(p,a,s.count(a))
    put(p,s.replace(a,b))
def props(s):return set(re.findall(r'(?m)^\s*(?:\[[^\n]*?\]\s*)*(_\w+)\s*\(',s.split('SubShader',1)[0]))
def name(s):return re.search(r'\bShader\s+"([^"]+)"',s).group(1)
# Outline shares its pass with ordinary outline variants. Opt-in everywhere,
# keep defaults OFF and declare the same properties in the pass providers.
source=read(pkg/'Shader/lts.shader').split('SubShader',1)[0]
texture_decl=[line.strip() for line in source.splitlines()
      if re.search(r'_NNPoiRGBA(?:TextureEnabled|[RGBA](?:AlbedoTex|TextureWeight))\s*\(',line)]
assert len(props('\n'.join(texture_decl)))==9
outline_decl='[Enum(Off,0,On,1)] _NNPoiOutlineEnabled ("NN Outline Extensions", Float) = 0'
changed=[];per_file={}
for p in (pkg/'Shader').rglob('*.shader'):
    s=read(p);oldprops=props(s)
    if '_NNPoiRGBAEnabled' not in oldprops:continue
    use=[outline_decl]
    if 'OutlineOnly' in name(s):
        assert '_NNPoiRGBATextureEnabled' not in oldprops
        use+=texture_decl
    new=props('\n'.join(use));assert not new&oldprops
    match=re.search(r'\bProperties\s*\{',s);assert match
    put(p,s[:match.end()]+'\n        '+'\n        '.join(use)+'\n'+s[match.end():])
    rel=p.relative_to(root).as_posix();changed.append(rel);per_file[rel]=new
assert len(changed)==44 and sum(len(x)==10 for x in per_file.values())==3
added=set().union(*per_file.values())
inc=pkg/'Shader/Includes'
edit(inc/'lil_common_input.hlsl','    float _NNPoiRGBAEnabled;','    float _NNPoiRGBAEnabled;\n    float _NNPoiOutlineEnabled;')
p=inc/'lil_pass_forward_normal.hlsl'
edit(p,'        OVERRIDE_OUTLINE_COLOR\n','''        OVERRIDE_OUTLINE_COLOR
        #if !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)
            if (_NNPoiOutlineEnabled > 0.5)
            {
                NN_POI_MAIN_CHROMATIZE
                NN_POI_MAIN_EXTENSIONS
            }
        #endif
''')
# Add masked emission only once, before the outline's existing alpha premultiply.
edit(p,'        // Premultiply\n        LIL_PREMULTIPLY\n    #else','''        // NN emission on the outline (base light pass only).
        #if !defined(LIL_PASS_FORWARDADD) && !defined(LIL_LITE) && !defined(LIL_GEM) && !defined(LIL_FAKESHADOW) && !defined(LIL_BAKER)
            if (_NNPoiOutlineEnabled > 0.5 && _NNPoiRGBAEnabled > 0.5 && _NNPoiRGBAEmissionEnabled > 0.5)
            {
                float4 nnOutlineEmissionMask = saturate(LIL_SAMPLE_2D(_NNPoiRGBAMask, sampler_MainTex, fd.uvMain));
                fd.col.rgb += nnOutlineEmissionMask.r * _NNPoiRGBAREmissionColor.rgb * max(0.0, _NNPoiRGBAREmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.g * _NNPoiRGBAGEmissionColor.rgb * max(0.0, _NNPoiRGBAGEmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.b * _NNPoiRGBABEmissionColor.rgb * max(0.0, _NNPoiRGBABEmissionStrength);
                fd.col.rgb += nnOutlineEmissionMask.a * _NNPoiRGBAAEmissionColor.rgb * max(0.0, _NNPoiRGBAAEmissionStrength);
            }
        #endif
        // Premultiply
        LIL_PREMULTIPLY
    #else''')
gui=pkg/'Editor/lilInspector/lilMainInspectorGUI.cs'
edit(gui,'                                    // NN extensions use native MaterialEditor controls; do not switch shader assets.','''                                    if(m_MaterialEditor.targets.All(t => t is Material mt && mt.HasProperty("_NNPoiOutlineEnabled") && mt.shader.name.Contains("Outline")))
                                    {
                                        lilEditorGUI.DrawLine();
                                        m_MaterialEditor.ShaderProperty(MaterialEditor.GetMaterialProperty(m_MaterialEditor.targets, "_NNPoiOutlineEnabled"), "NN追加機能を輪郭線にも適用");
                                        EditorGUILayout.HelpBox("輪郭線UVを使用して色度・色相・RGBA色合成・テクスチャ・発光を適用します。法線やPBRは輪郭線には適用しません。", MessageType.Info);
                                    }
                                    // NN extensions use native MaterialEditor controls; do not switch shader assets.''')
v=pkg/'Editor/NNShaderValidationWindow.cs'
edit(v,'validatorVersion="0.2.0-alpha.16"','validatorVersion="0.2.0-alpha.17"')
edit(v,'            // Same controlled fur geometry for NN and stock reference.','''            if(m.shader.name.Contains("OutlineOnly"))
            {
                T(m,"_OutlineTex",pattern);C(m,"_OutlineColor",new Color(.65f,.75f,.85f,1));
                F(m,"_OutlineWidth",.12f);F(m,"_OutlineEnableLighting",0);
                C(m,"_OutlineLitColor",new Color(0,0,0,0));
            }
            // Same controlled fur geometry for NN and stock reference.''')
edit(v,'            if(mat.shader.name.Contains("Fur")) size=Mathf.Max(size,192);','            if(mat.shader.name.Contains("Fur") || mat.shader.name.Contains("OutlineOnly")) size=Mathf.Max(size,192);')
edit(v,'        static IEnumerable<Probe> Probes(Texture2D[] masks,Texture2D normal,Texture2D pattern)','''        static IEnumerable<Probe> OutlineProbes(Texture2D pattern)
        {
            yield return new Probe{name="Outline Color",required=new[]{"_OutlineColor"},off=m=>C(m,"_OutlineColor",new Color(.65f,.75f,.85f,1)),on=m=>C(m,"_OutlineColor",new Color(.9f,.15f,.3f,1))};
            yield return new Probe{name="Outline Texture",required=new[]{"_OutlineTex"},off=m=>T(m,"_OutlineTex",Texture2D.whiteTexture),on=m=>T(m,"_OutlineTex",pattern)};
            yield return new Probe{name="Outline Width",required=new[]{"_OutlineWidth"},off=m=>F(m,"_OutlineWidth",.04f),on=m=>F(m,"_OutlineWidth",.18f)};
            yield return new Probe{name="Outline HSVG",required=new[]{"_OutlineTexHSVG","_OutlineTex"},off=m=>V(m,"_OutlineTexHSVG",new Vector4(0,1,1,1)),on=m=>V(m,"_OutlineTexHSVG",new Vector4(.3f,.4f,.6f,1.5f))};
            yield return new Probe{name="Outline Lighting",required=new[]{"_OutlineEnableLighting"},off=m=>F(m,"_OutlineEnableLighting",0),on=m=>F(m,"_OutlineEnableLighting",1)};
            yield return new Probe{name="NN Outline Enable",required=new[]{"_NNPoiOutlineEnabled","_NNPoiChromatize"},setup=m=>F(m,"_NNPoiChromatize",2),off=m=>F(m,"_NNPoiOutlineEnabled",0),on=m=>F(m,"_NNPoiOutlineEnabled",1)};
        }
        static bool SurfaceOnlyProbe(string name)
        {
            return name.EndsWith(" normal") || name.EndsWith(" Metallic") || name.EndsWith(" Smoothness");
        }
        static void IsolateFurSurface(Material m)
        {
            V(m,"_FurVector",new Vector4(0,0,1,0));
            T(m,"_FurMask",Texture2D.blackTexture);
            T(m,"_FurLengthMask",Texture2D.blackTexture);
        }
        static IEnumerable<Probe> Probes(Texture2D[] masks,Texture2D normal,Texture2D pattern)''')
edit(v,'                        foreach(var p in Probes(masks,normal,pattern))','''                        bool outlineOnly=s.name.Contains("OutlineOnly");
                        var probes=Probes(masks,normal,pattern);
                        if(outlineOnly) probes=probes.Concat(OutlineProbes(pattern));
                        foreach(var p in probes)''')
edit(v,'                            if(!p.required.All(baseline.HasProperty)){Add(report,s,p.name,"対象外","必要プロパティなし");continue;}','''                            if(outlineOnly && !p.name.StartsWith("Outline ") && p.name!="NN Outline Enable" &&
                               (!p.required.Any(k=>k.StartsWith("_NNPoi")) || SurfaceOnlyProbe(p.name)))
                            {Add(report,s,p.name,"対象外","輪郭線専用パスでは通常表面機能は使用しない");continue;}
                            if(!p.required.All(baseline.HasProperty)){Add(report,s,p.name,"対象外","必要プロパティなし");continue;}''')
edit(v,'                                p.setup?.Invoke(a);p.setup?.Invoke(b);p.off(a);p.on(b);','''                                if(outlineOnly && p.name!="NN Outline Enable" && p.required.Any(k=>k.StartsWith("_NNPoi")))
                                {F(a,"_NNPoiOutlineEnabled",1);F(b,"_NNPoiOutlineEnabled",1);}
                                p.setup?.Invoke(a);p.setup?.Invoke(b);p.off(a);p.on(b);
                                bool furSurface=s.name.Contains("Fur") && !s.name.Contains("FurOnly") && SurfaceOnlyProbe(p.name);
                                if(furSurface){IsolateFurSurface(a);IsolateFurSurface(b);}''')
edit(v,'                                var row=report.results[report.results.Count-1];row.referenceShader=compare?stock.name:"";','''                                var row=report.results[report.results.Count-1];
                                if(furSurface)row.detail+=" / Fur土台専用条件（毛束長0・マスク黒）";
                                if(outlineOnly)row.detail+=" / 輪郭線専用条件";
                                row.referenceShader=compare?stock.name:"";''')
m=json.loads(read(pkg/'package.json'));assert m['version']=='0.2.0-alpha.16'
m['version']=version;m['url']=m['url'].replace('alpha.16','alpha.17');m['description']='lilToon-first NN shader with opt-in outline color, textures and emission; outline and isolated fur validation; Unity validation pending.'
put(pkg/'package.json',json.dumps(m,ensure_ascii=False,indent=2)+'\n')
edit(pkg/'Editor/NNUpdateNotice.cs','"0.2.0-alpha.16"','"0.2.0-alpha.17"')
edit(root/'docs/changelog.html','<h2>0.2.0-alpha.16</h2>','<h2>0.2.0-alpha.17</h2><p>輪郭線にNN色度・色相・RGBA色合成・個別テクスチャ・発光を任意適用。Outline Only専用検証追加、非対応表面機能を区別。Fur土台専用の法線・反射検証を追加。初期値OFF、Unity実機未検証。</p><h2>0.2.0-alpha.16</h2>')
allowed=set(changed)|{'package/package.json','package/Editor/NNUpdateNotice.cs','package/Editor/NNShaderValidationWindow.cs','package/Editor/lilInspector/lilMainInspectorGUI.cs','package/Shader/Includes/lil_common_input.hlsl','package/Shader/Includes/lil_common_frag.hlsl','package/Shader/Includes/lil_pass_forward_normal.hlsl','package/Shader/Includes/lil_pass_forward_fur.hlsl'}
for rel in git('ls-tree','-r','--name-only',base,'package').decode().splitlines():
    p=root/rel;assert p.is_file(),rel
    before=git('show',base+':'+rel)
    if rel not in allowed:assert p.read_bytes()==before,rel
    if p.suffix=='.shader':
        old=before.decode('utf-8-sig');now=read(p)
        assert name(old)==name(now) and props(old)<=props(now),rel
        if rel in changed:assert props(now)-props(old)==per_file[rel],rel
assert len(list(pkg.rglob('*.shader')))==66
report={'version':version,'changed_shader_count':len(changed),'changed_shader_files':sorted(changed),'shader_count':66,'new_properties':sorted(added),'properties_per_file':{k:len(v) for k,v in per_file.items()},'all_existing_meta_unchanged':True,'legacy_shader_unchanged':True,'default_off':True,'unity_tested':False,'limitations':['Outline extensions opt-in; outline normal/PBR unsupported','Surface-only Fur probes use zero strand length and black masks; actual isolation must be confirmed by Unity render','Unity shader variants and VRChat build retention not tested']}
put(root/'extension-0217-report.json',json.dumps(report,ensure_ascii=False,indent=2)+'\n')
subprocess.run(['python3',str(root/'build_vpm.py')],cwd=root,check=True)
z=root/'docs/packages'/f"{m['name']}-{version}.zip"
idx=json.loads(read(root/'docs/index.json'))['packages'][m['name']]['versions']
assert '0.2.0-alpha.16' in idx and hashlib.sha256(z.read_bytes()).hexdigest()==idx[version]['zipSHA256']
with zipfile.ZipFile(z) as f:
    assert f.testzip() is None
    for p in pkg.rglob('*'):
        if p.is_file():assert f.read(p.relative_to(pkg).as_posix())==p.read_bytes()
print(json.dumps(report,ensure_ascii=False))
