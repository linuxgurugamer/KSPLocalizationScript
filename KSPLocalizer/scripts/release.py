#!/usr/bin/env python3
"""Build/test/publish a framework-dependent release candidate (Python 3.9+)."""
import argparse, hashlib, pathlib, re, shutil, subprocess, tempfile, zipfile
ROOT = pathlib.Path(__file__).resolve().parents[1]
p = argparse.ArgumentParser(); p.add_argument('--output', type=pathlib.Path, required=True); a = p.parse_args()
output = a.output.resolve(); output.mkdir(parents=True, exist_ok=True)
version = re.search(r'FullVersion = "([0-9.]+)"', (ROOT/'VersionInfo.cs').read_text()).group(1)
def run(*args): subprocess.run(args, cwd=ROOT, check=True)
run('dotnet','test','Tests/KSPLocalizer.Tests.csproj','-c','Release','-p:SkipLegacyRelease=true')
with tempfile.TemporaryDirectory() as tmp:
    stage = pathlib.Path(tmp)/'publish'
    run('dotnet','publish','KSPLocalizer.csproj','-c','Release','--self-contained','false','-p:UseAppHost=false','-p:SkipLegacyRelease=true','-o',str(stage))
    for name in ('KSPLocalizer.dll','KSPLocalizer.Core.dll','KSPLocalizer.deps.json','KSPLocalizer.runtimeconfig.json','BuildHost-netcore/Microsoft.CodeAnalysis.Workspaces.MSBuild.BuildHost.dll','Rules/UnityIMGUI.ini'):
        if not (stage/name).is_file(): raise RuntimeError('Missing published dependency: '+name)
    run('dotnet',str(stage/'KSPLocalizer.dll'),'--version')
    run('dotnet',str(stage/'KSPLocalizer.dll'),'scan','--help')
    for name in ('README.md','PHASE-9.9.md','USER_GUIDE.md','GUI_USER_GUIDE.md','CHANGELOG.md','RELEASE_CHECKLIST.md'): shutil.copy2(ROOT/name,stage/name)
    archive=output/f'KSPLocalizer_{version}_RC.zip'
    with zipfile.ZipFile(archive,'x',zipfile.ZIP_DEFLATED) as z:
        for f in sorted(stage.rglob('*')):
            if f.is_file(): z.write(f,f.relative_to(stage).as_posix())
    with zipfile.ZipFile(archive) as z:
        if z.testzip(): raise RuntimeError('Corrupt release archive')
    archive.with_suffix('.zip.sha256').write_text(hashlib.sha256(archive.read_bytes()).hexdigest()+'  '+archive.name+'\n')
