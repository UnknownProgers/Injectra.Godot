"""Build the addon ZIP and check the matching analyzer package."""
import os
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

version = os.environ["PACKAGE_VERSION"]
release = Path("release")
source = Path("Core/addons/injectra")
destination = Path("addons/injectra")

with ZipFile(release / f"Injectra.Godot.Generation.{version}.nupkg") as package:
    analyzer = "analyzers/dotnet/cs/Injectra.Godot.Generation.dll"
    if [name for name in package.namelist() if name.endswith(".dll")] != [analyzer]:
        raise SystemExit("Expected only the method generator DLL under analyzers/dotnet/cs.")
    for name in ("README.md", "Icon.png", analyzer):
        package.read(name)

if f'version = "{version}"' not in (source / "plugin.cfg").read_text().splitlines():
    raise SystemExit("plugin.cfg version does not match the generator.")

readme = Path("README.md").read_text(encoding="utf-8")
readme = readme.replace('src="Core/addons/injectra/icons/', 'src="icons/')
repo = "https://github.com/UnknownProgers/Injectra.Godot"
for path in ("Core/Demo", "Generator/README.md", "Core/Benchmarks/README.md"):
    view = "blob" if path.endswith(".md") else "tree"
    readme = readme.replace(f"]({path})", f"]({repo}/{view}/v{version}/{path})")

with ZipFile(release / f"Injectra.Godot-{version}.zip", "w", ZIP_DEFLATED) as archive:
    for file in sorted(source.rglob("*")):
        if file.is_file() and file.suffix in {".cs", ".uid", ".png", ".svg", ".cfg", ".tscn"}:
            archive.write(file, destination / file.relative_to(source))
    archive.writestr(str(destination / "README.md"), readme)
    archive.write("LICENSE", destination / "LICENSE")
