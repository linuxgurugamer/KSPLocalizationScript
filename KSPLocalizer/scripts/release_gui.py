#!/usr/bin/env python3
"""Publish a RID-specific framework-dependent GUI archive; Python 3.9+."""
import argparse, hashlib, pathlib, re, shutil, subprocess, tempfile, zipfile, tarfile
from publish_release import verify_gui
ROOT = pathlib.Path(__file__).resolve().parents[1]
GUI = ROOT.parent / 'KSPLocalizer.GUI'
TEST = ROOT.parent / 'KSPLocalizer.GUI.Tests' / 'KSPLocalizer.GUI.Tests.csproj'
RIDS = ('win-x64', 'win-arm64', 'linux-x64', 'linux-arm64', 'osx-x64', 'osx-arm64')
def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--rid', required=True, choices=RIDS)
    p.add_argument('--output', required=True, type=pathlib.Path)
    p.add_argument('--skip-tests', action='store_true')
    a = p.parse_args()
    out = a.output.resolve(); out.mkdir(parents=True, exist_ok=True)
    version = re.search(r'FullVersion = "([0-9.]+)"', (ROOT/'VersionInfo.cs').read_text()).group(1)
    windows = a.rid.startswith('win-')
    archive = out / f'KSPLocalizer_GUI_{version}_{a.rid}{".zip" if windows else ".tar.gz"}'
    checksum = archive.with_name(archive.name + '.sha256')
    if archive.exists() or checksum.exists(): raise FileExistsError(archive)
    def run(*args): subprocess.run(args, cwd=ROOT, check=True)
    if not a.skip_tests:
        run('dotnet', 'test', 'Tests/KSPLocalizer.Tests.csproj', '-c', 'Release', '-p:SkipLegacyRelease=true')
        run('dotnet', 'test', str(TEST), '-c', 'Release')
    with tempfile.TemporaryDirectory() as tmp:
        stage = pathlib.Path(tmp)/'publish'
        run('dotnet','publish',str(GUI/'KSPLocalizer.GUI.csproj'),'-c','Release','-r',a.rid,'--self-contained','false','-p:UseAppHost=true','-o',str(stage))
        executable = stage / ('KSPLocalizer.GUI.exe' if windows else 'KSPLocalizer.GUI')
        for name in (executable.name,'KSPLocalizer.GUI.dll','KSPLocalizer.Core.dll','KSPLocalizer.GUI.runtimeconfig.json','KSPLocalizer.GUI.deps.json','Rules/UnityIMGUI.ini','BuildHost-netcore/Microsoft.CodeAnalysis.Workspaces.MSBuild.BuildHost.dll'):
            if not (stage/name).is_file(): raise RuntimeError('Missing published dependency: '+name)
        verify_gui(stage, a.rid)
        if not windows: executable.chmod(0o755)
        for name in ('README.md','USER_GUIDE.md','PHASE-10.11.md','GUI_USER_GUIDE.md','CHANGELOG.md','RELEASE_CHECKLIST.md'): shutil.copy2(ROOT/name,stage/name)
        if windows:
            with zipfile.ZipFile(archive,'x',zipfile.ZIP_DEFLATED) as z:
                for f in sorted(stage.rglob('*')):
                    if f.is_file(): z.write(f,f.relative_to(stage).as_posix())
            with zipfile.ZipFile(archive) as z:
                if z.testzip(): raise RuntimeError('Corrupt archive')
        else:
            with tarfile.open(archive,'x:gz') as t:
                for f in sorted(stage.iterdir()): t.add(f,arcname=f.name)
            with tarfile.open(archive,'r:gz') as t:
                for member in t:
                    if member.isfile():
                        with t.extractfile(member) as stream:
                            while stream.read(1024*1024): pass
        checksum.write_text(hashlib.sha256(archive.read_bytes()).hexdigest()+'  '+archive.name+'\n')
    print(archive)
if __name__ == '__main__': main()
