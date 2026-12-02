#!/usr/bin/env python3
"""Create a standalone plugin project from the documented sample plugin."""

import argparse
import os
import re
import shutil
from pathlib import Path


ROOT = Path(__file__).resolve().parent.parent
SAMPLE = ROOT / "docs" / "examples" / "SampleTablePlugin"
CONTRACTS = ROOT / "Contracts" / "Plugin" / "ClubGear.Plugin.Contracts.csproj"


def fail(message: str) -> None:
    raise SystemExit(f"Error: {message}")


def main() -> None:
    parser = argparse.ArgumentParser(
        description="Scaffold a standalone plugin from docs/examples/SampleTablePlugin."
    )
    parser.add_argument("plugin_name", help="C# identifier in PascalCase, for example ClubLibrary")
    parser.add_argument("module_id", help="Unique module key, for example clubgear.plugin.clublibrary")
    parser.add_argument(
        "parent_directory",
        nargs="?",
        default=str(ROOT.parent),
        help="Parent directory for the new plugin folder (default: sibling of the ClubGear checkout)",
    )
    parser.add_argument("--display-name", help="Human-readable plugin name; defaults to plugin_name")
    args = parser.parse_args()

    if not re.fullmatch(r"[A-Za-z][A-Za-z0-9]*", args.plugin_name):
        fail("plugin_name must be a C# identifier in PascalCase (letters and digits only).")

    module_id = args.module_id.strip()
    if not re.fullmatch(r"[a-z0-9][a-z0-9.-]{2,127}", module_id) or ".." in module_id or module_id.endswith("."):
        fail("module_id must be a lowercase, dot-separated plugin key, for example org.plugin.clublibrary.")

    parent = Path(args.parent_directory).expanduser().resolve()
    destination = parent / args.plugin_name
    if destination == ROOT or ROOT in destination.parents:
        fail("destination must be outside the ClubGear core checkout; plugins use independent repositories.")
    if destination.exists():
        fail(f"destination already exists; refusing to overwrite: {destination}")
    if not SAMPLE.is_dir() or not CONTRACTS.is_file():
        fail("sample sources or the public plugin contract project are missing.")

    display_name = args.display_name or args.plugin_name
    module_suffix = module_id.rsplit(".", 1)[-1]
    permission_prefix = re.sub(r"[^a-z0-9]+", ".", module_suffix).strip(".")
    if not permission_prefix:
        fail("module_id must end with a segment containing letters or digits.")

    destination.parent.mkdir(parents=True, exist_ok=True)
    shutil.copytree(SAMPLE, destination, ignore=shutil.ignore_patterns("bin", "obj", ".git", "README.md"))

    old_project = destination / "SampleTable.Plugin.csproj"
    new_project = destination / f"{args.plugin_name}.Plugin.csproj"
    old_project.rename(new_project)

    for source_file in list(destination.iterdir()):
        if source_file.is_file() and source_file.name.startswith("SampleTable"):
            source_file.rename(source_file.with_name(source_file.name.replace("SampleTable", args.plugin_name, 1)))

    replacements = [
        ("SampleTable", args.plugin_name),
        ("Sample Table Plugin", display_name),
        ("Beispieltabelle", display_name),
        ("clubgear.plugin.sampletable", module_id),
        ("sampletable", permission_prefix),
    ]
    for path in destination.rglob("*"):
        if not path.is_file() or path.suffix not in {".cs", ".csproj", ".json", ".md"}:
            continue
        text = path.read_text(encoding="utf-8")
        for old, new in replacements:
            text = text.replace(old, new)
        if path == new_project:
            contract_reference = Path(os.path.relpath(CONTRACTS, destination))
            text = re.sub(
                r'<ProjectReference Include="[^"]+"\s*/>',
                f'<ProjectReference Include="{contract_reference.as_posix()}" />',
                text,
                count=1,
            )
        path.write_text(text, encoding="utf-8")

    readme = f"""# {display_name}

Scaffolded from the ClubGear Sample Table Plugin. Review `plugin.json`, permissions, sample data,
and the required contract version before packaging.

Build from this checkout:

```bash
dotnet build {args.plugin_name}.Plugin.csproj
```
"""
    (destination / "README.md").write_text(readme, encoding="utf-8")
    print(f"Created plugin scaffold: {destination}")
    print("Next: review permissions and sample data, then build the generated project.")


if __name__ == "__main__":
    main()
