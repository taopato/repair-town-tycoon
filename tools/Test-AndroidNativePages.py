"""Check 16 KB ELF LOAD alignment in a built Android APK or AAB."""

import argparse
import re
import struct
import zipfile
from pathlib import Path


PAGE_SIZE = 16 * 1024
NATIVE_LIBRARY = re.compile(r"(?:^|/)lib/(arm64-v8a|x86_64)/[^/]+\.so$")


def check_library(stream):
    header = stream.read(64)
    if len(header) != 64 or header[:6] != b"\x7fELF\x02\x01":
        raise ValueError("expected a little-endian 64-bit ELF")
    program_offset = struct.unpack_from("<Q", header, 32)[0]
    entry_size, entry_count = struct.unpack_from("<HH", header, 54)
    if program_offset < len(header) or entry_size < 56 or entry_count == 0:
        raise ValueError("invalid program header table")

    stream.seek(program_offset)
    load_segments = 0
    for _ in range(entry_count):
        entry = stream.read(entry_size)
        if len(entry) != entry_size:
            raise ValueError("truncated program header table")
        segment_type, _, offset, address, _, _, _, alignment = struct.unpack_from("<IIQQQQQQ", entry)
        if segment_type != 1:
            continue
        load_segments += 1
        if alignment < PAGE_SIZE or offset % PAGE_SIZE != address % PAGE_SIZE:
            raise ValueError(f"LOAD segment {load_segments} uses alignment 0x{alignment:x}")
    if load_segments == 0:
        raise ValueError("no LOAD segments")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("package", type=Path)
    args = parser.parse_args()
    failures = 0
    with zipfile.ZipFile(args.package) as package:
        libraries = [entry for entry in package.infolist() if NATIVE_LIBRARY.search(entry.filename)]
        if not any("/arm64-v8a/" in entry.filename for entry in libraries):
            print("FAIL ARM64 libraries are missing")
            failures += 1
        for entry in libraries:
            try:
                with package.open(entry) as stream:
                    check_library(stream)
                print(f"PASS {entry.filename}")
            except ValueError as error:
                print(f"FAIL {entry.filename}: {error}")
                failures += 1
    return 1 if failures else 0


if __name__ == "__main__":
    raise SystemExit(main())
