"""Complete a signed Mac editor bundle without sharing GitHub credentials with the worker."""

import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
from xml.etree import ElementTree
from zipfile import ZipFile


def complete(base: Path, output: Path, tag: str, sha: str) -> None:
    repo = "joygram/godot-enhanced"
    version = tag.removeprefix("dotnet-web-")
    prefix = f"godot-{version}-enhanced.dotnet-web.macos-arm64/"
    release = json.loads(subprocess.check_output([
        "gh", "release", "view", tag, "-R", repo, "--json", "targetCommitish,assets,isDraft",
    ]))
    if not release["isDraft"] or release["targetCommitish"] != sha:
        raise ValueError("Unexpected C# draft")
    digests = {asset["name"]: asset["digest"] for asset in release["assets"] if asset["state"] == "uploaded"}
    with tempfile.TemporaryDirectory(dir=output.parent) as folder:
        archive = Path(folder) / output.name
        shutil.copyfile(base, archive)
        with ZipFile(archive, "a") as kit:
            if kit.testzip() or kit.read(prefix + "kit-commit.txt").decode().strip() != sha:
                raise ValueError("Incorrect macOS editor revision")
            if not kit.getinfo(prefix + "Godot.app/Contents/MacOS/Godot").file_size:
                raise ValueError("Missing macOS executable")
            for mode in ("debug", "release"):
                for suffix, runtime in (("", "mono"), (".nothreads", "mono"), (".nothreads", "coreclr"), ("", "coreclr12")):
                    name = f"godot.web.template_{mode}.wasm32{suffix}.{runtime}.zip"
                    path = Path(folder) / name
                    subprocess.run(["gh", "release", "download", tag, "-R", repo, "-p", name, "-D", folder], check=True)
                    if "sha256:" + hashlib.sha256(path.read_bytes()).hexdigest() != digests[name]:
                        raise ValueError(f"Corrupt {name}")
                    with ZipFile(path) as template:
                        props = ElementTree.fromstring(template.read("godotEnhancedSharp.props"))
                        if props.findtext("PropertyGroup/GodotEnhancedIdentity") != "ge-" + version:
                            raise ValueError(f"Unexpected version in {name}")
                        if sha.encode() not in template.read("godot.wasm") or template.testzip():
                            raise ValueError(f"Invalid template {name}")
                    target = prefix + f"web_{runtime}_" + ("nothreads_" if suffix else "") + mode + ".zip"
                    if target in kit.namelist():
                        raise ValueError(f"Duplicate {target}")
                    kit.write(path, target)
        archive.replace(output)


if __name__ == "__main__":
    complete(Path(sys.argv[1]), Path(sys.argv[2]), sys.argv[3], sys.argv[4])
