"""Check a SMAPI release ZIP without extracting files or executing mods."""

import argparse
import json
from pathlib import PurePosixPath
import re
import stat
import sys
import zipfile
import zlib


RUNTIME = {
    "stardew valley.dll", "stardew valley.exe", "stardewvalley.dll",
    "stardewvalley.exe", "stardewmoddingapi.dll", "stardewmoddingapi.exe",
    "monogame.framework.dll", "0harmony.dll", "xna.framework.dll",
}
TOKEN = re.compile(r'"(?:[^"\\]|\\.)*"|//[^\n\r]*|/\*.*?\*/|[,}\]]', re.S)
MAX_BYTES = 4 * 1024 * 1024


def parse_json(data):
    # Use a string-aware pass so a URL, comma or comment inside text stays intact.
    source = data.decode("utf-8-sig")
    chars = list(source)
    for match in TOKEN.finditer(source):
        if match[0].startswith("/"):
            chars[match.start():match.end()] = re.sub(r"[^\r\n]", " ", match[0])
    source = "".join(chars)
    for match in TOKEN.finditer(source):
        if match[0] in ("]", "}"):
            i = match.start() - 1
            while i >= 0 and chars[i].isspace():
                i -= 1
            if i >= 0 and chars[i] == ",":
                j = i - 1
                while j >= 0 and chars[j].isspace():
                    j -= 1
                if j >= 0 and chars[j] not in "[{,":
                    chars[i] = " "

    def invalid(value):
        raise ValueError(f"invalid number {value}")

    def to_object(pairs):
        result = {}
        for key, value in pairs:
            if key in result:
                raise ValueError(f"duplicate JSON key {key!r}")
            result[key] = value
        return result

    value = json.loads("".join(chars), parse_constant=invalid, object_pairs_hook=to_object)
    if not isinstance(value, dict):
        raise ValueError("expected a JSON object")
    return value


def safe(path):
    return not re.search(r'[\x00-\x1f:\\]', path) and all(
        part and not part.endswith((".", " ")) for part in path.split("/")
    )


def check(path):
    errors, warnings, mods = [], [], {}
    files, names, references = {}, {}, []
    collisions = set()
    report = {"mods": [], "errors": errors, "warnings": warnings}

    def read_json(name):
        try:
            if files[name].file_size > MAX_BYTES:
                raise ValueError("JSON exceeds the 4 MiB limit")
            with archive.open(files[name]) as stream:
                return parse_json(stream.read(MAX_BYTES + 1))
        except (ValueError, RuntimeError, OSError, EOFError, zipfile.BadZipFile, zlib.error) as exc:
            errors.append(f"{name}: {exc}")

    def require(folder, filename):
        full = folder + filename
        if full in files:
            if files[full].file_size == 0:
                errors.append(f"{full}: file is empty")
                return False
            return True
        actual = names.get(full.casefold())
        if actual in files:
            errors.append(f"Case mismatch: expected {full}, found {actual}")
        else:
            key = (PurePosixPath(folder.casefold()), PurePosixPath(filename).name.casefold())
            matches = dlls.get(key, [])
            unique = len(matches) == 1 and matches[0].casefold() not in collisions
            hint = f" (found {matches[0]})" if unique else ""
            errors.append(f"Missing {full}{hint}")
        return False

    def inspect_manifest(name):
        folder, _, leaf = name.rpartition("/")
        folder += "/" if folder else ""
        if leaf != "manifest.json":
            errors.append(f"{name}: use lowercase manifest.json")
        obj = read_json(name)
        if obj is None:
            return
        fields = {key.casefold(): value for key, value in obj.items()}
        if len(fields) != len(obj):
            errors.append(f"{name}: repeated field with different capitalization")
        for key in ("Name", "Author", "Description", "UniqueID", "Version"):
            value = fields.get(key.lower())
            if not isinstance(value, str) or not value.strip():
                errors.append(f"{name}: expected a nonempty {key}")
        uid = fields.get("uniqueid")
        if isinstance(uid, str) and uid.strip():
            if uid.casefold() in mods:
                errors.append(f"{name}: duplicate UniqueID {uid} in {mods[uid.casefold()]}")
            mods[uid.casefold()] = name
            report["mods"].append(uid)
        if fields.get("version") == "%ProjectVersion%":
            errors.append(f"{name}: replace %ProjectVersion% before publishing")
        dll, pack = fields.get("entrydll"), fields.get("contentpackfor")
        if (dll is None) == (pack is None):
            errors.append(f"{name}: specify exactly one of EntryDll and ContentPackFor")
        elif dll is not None:
            if not isinstance(dll, str) or not safe(dll) or not dll.lower().endswith(".dll"):
                errors.append(f"{name}: invalid EntryDll")
            else:
                require(folder, dll)
        elif isinstance(pack, dict) and get_id(pack):
            target = get_id(pack)
            references.append((name, target))
            if target.casefold() == "pathoschild.contentpatcher" and require(folder, "content.json"):
                read_json(folder + "content.json")
        else:
            errors.append(f"{name}: expected ContentPackFor.UniqueID")
        dependencies = fields.get("dependencies", [])
        if not isinstance(dependencies, list):
            errors.append(f"{name}: expected Dependencies array")
        else:
            for dep in dependencies:
                if not isinstance(dep, dict) or not get_id(dep):
                    errors.append(f"{name}: dependency lacks UniqueID")
                else:
                    references.append((name, get_id(dep)))

    def get_id(obj):
        uid = next((v for k, v in obj.items() if k.casefold() == "uniqueid"), None)
        return uid.strip() if isinstance(uid, str) else ""

    try:
        with zipfile.ZipFile(path) as archive:
            for info in archive.infolist():
                raw = info.orig_filename
                name = raw.removesuffix("/")
                if not safe(name) or stat.S_ISLNK(info.external_attr >> 16):
                    errors.append(f"Unsafe path or symlink: {raw!r}")
                    continue
                key = name.casefold()
                if key in names:
                    collisions.add(key)
                    errors.append(f"Duplicate or case collision: {names[key]} and {name}")
                    continue
                names[key] = name
                if not info.is_dir():
                    files[name] = info
                    if key.rsplit("/", 1)[-1] in RUNTIME:
                        errors.append(f"{name}: remove bundled game or runtime assembly")
            manifests = [n for n in files if n.rsplit("/", 1)[-1].lower() == "manifest.json"]
            if not manifests:
                errors.append("Missing manifest.json")
            # The nearest manifest owns the DLL, even when one mod is inside another.
            mod_dirs = {PurePosixPath(name.casefold()).parent for name in manifests}
            dlls = {}
            for name in files:
                if name.lower().endswith(".dll"):
                    dll = PurePosixPath(name.casefold())
                    owner = next((p for p in dll.parents if p in mod_dirs), None)
                    if owner is not None:
                        dlls.setdefault((owner, dll.name), []).append(name)
            for manifest in sorted(manifests):
                inspect_manifest(manifest)
    except (OSError, zipfile.BadZipFile, ValueError, EOFError, NotImplementedError) as exc:
        errors.append(f"Cannot read ZIP: {exc}")
    for owner, dep in references:
        found = mods.get(dep.casefold())
        if found == owner:
            errors.append(f"{owner}: depends on itself")
        elif found:
            warnings.append(f"{owner}: bundled dependency {dep} at {found}. Check redistribution rights.")
    return report


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive")
    parser.add_argument("--json", action="store_true", help="emit machine-readable results")
    args = parser.parse_args()
    result = check(args.archive)
    if args.json:
        print(json.dumps(result, indent=2))
    else:
        for label in ("mods", "errors", "warnings"):
            for message in result[label]:
                print(f"{label[:-1].upper()}: {message}")
        print(f"{len(result['mods'])} mod(s), {len(result['errors'])} error(s), "
              f"{len(result['warnings'])} warning(s)")
    return int(bool(result["errors"]))


if __name__ == "__main__":
    sys.stdout.reconfigure(errors="backslashreplace")
    sys.exit(main())
