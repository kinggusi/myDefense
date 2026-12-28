"""Bound the public Android import cache. Never archive the whole Unity Library."""
import json
import os
from pathlib import Path
import shutil
import stat
import sys

LIBRARY = Path("Client/Library")
DATABASES = ("ArtifactDB", "SourceAssetDB")
FOLDERS = ("Artifacts", "ShaderCache")
MARKER = ".android-import-inventory"
PATHS = (*DATABASES, *FOLDERS, MARKER)
MAX_IMPORT = 2560 * 1024**2
MAX_TOTAL = 8 * 1024**3


def inventory(root):
    # Count actual files, not allocated disk blocks (Unity databases can be sparse).
    def size(path):
        info = path.lstat()
        if not stat.S_ISREG(info.st_mode) or info.st_nlink != 1:
            raise ValueError("Unexpected link or special file")
        return info.st_size

    def fail(error):
        raise error

    result = {}
    for name in DATABASES:
        result[name] = size(root / name)
        if not result[name]:
            raise ValueError("Empty Unity database")
    for name in FOLDERS:
        count = total = 0
        for directory, dirs, files in os.walk(root / name, onerror=fail):
            if Path(directory).is_symlink() or any((Path(directory) / d).is_symlink() for d in dirs):
                raise ValueError("Unexpected symlink")
            for file in files:
                total += size(Path(directory) / file)
                count += 1
        if not total:
            raise ValueError("Empty Unity imports")
        result[name] = total
        result[name + "Count"] = count
    return result


def prepare_save(root, used):
    if type(used) is not int or not 0 <= used < MAX_TOTAL or root.is_symlink():
        return False
    info = inventory(root)
    marker = json.dumps(info)
    size = sum(info[name] for name in DATABASES + FOLDERS) + len(marker)
    print(f"Repository cache: {used} bytes; Unity imports: {size} bytes", file=sys.stderr)
    if size > MAX_IMPORT or used + size > MAX_TOTAL:
        return False
    with (root / MARKER).open("x", encoding="ascii") as output:
        output.write(marker)
    return True


def restore(root, exact):
    if root.is_symlink():
        raise ValueError("Unsafe Library root")
    marker = root / MARKER
    try:
        if exact and not marker.is_symlink() and json.loads(marker.read_text("ascii")) == inventory(root):
            marker.unlink()
            return True
    except (OSError, ValueError):
        pass
    for name in PATHS:
        path = root / name
        if not path.is_symlink() and path.is_dir():
            shutil.rmtree(path)
        else:
            path.unlink(missing_ok=True)
    return False


if __name__ == "__main__":
    if sys.argv[1] == "paths":
        print("paths<<END", *((LIBRARY / name).as_posix() for name in PATHS), "END", sep="\n")
    elif sys.argv[1] == "restore":
        print("Unity imports restored" if restore(LIBRARY, os.environ["EXACT_HIT"] == "true") else "Cold import")
    elif sys.argv[1] == "budget":
        try:
            save = prepare_save(LIBRARY, json.load(sys.stdin)["active_caches_size_in_bytes"])
        except (OSError, ValueError, KeyError, TypeError):
            save = False
        print("save=true" if save else "save=false")
