#!/usr/bin/env python3
# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Fetch a tagged release's host inputs whose pinned locations are gone.

A pin names its bytes by digest. When a host drops an archive that a tag pins (Ubuntu's
pool drops superseded packages), the current toolchain's pin of the same digest says where
those bytes are now. This writes them where the tag's own build looks first, its download
cache, and the tag's build checks their digest again."""

from __future__ import annotations

import argparse
from collections.abc import Callable, Iterator
import hashlib
import json
import posixpath
from pathlib import Path
import sys
import urllib.error
import urllib.request
from urllib.parse import urlparse


Opener = Callable[[urllib.request.Request, float], object]


def pins(node: object) -> Iterator[tuple[str, str]]:
    """Each location and digest: "url" with "sha256", or "<name>Url" with "<name>Sha256"."""
    if isinstance(node, dict):
        for key, location in node.items():
            digest = "sha256" if key == "url" else key[:-3] + "Sha256" if key.endswith("Url") else None
            if digest is not None and isinstance(location, str) and isinstance(node.get(digest), str):
                yield location, node[digest]
        for value in node.values():
            yield from pins(value)
    elif isinstance(node, list):
        for value in node:
            yield from pins(value)


def host_pins(root: Path, rid: str) -> list[tuple[str, str]]:
    """The pins a host's build reads: the shared host artifacts and the host's own."""
    artifacts = json.loads((root / "eng" / "toolchain.json").read_text(encoding="utf-8"))["hostArtifacts"]
    shared = {key: value for key, value in artifacts.items() if key != "hosts"}
    return [*pins(shared), *pins(artifacts["hosts"].get(rid, {}))]


def gone(url: str, opener: Opener) -> bool:
    """Whether the host answers that the file is gone. Any other answer leaves the file to the tag's
    build; no answer at all stops here, because nothing says whether the file moved."""
    try:
        with opener(urllib.request.Request(url, method="HEAD"), 60):
            return False
    except urllib.error.HTTPError as error:
        return error.code in (404, 410)
    except urllib.error.URLError as error:
        raise SystemExit(f"Cannot reach {url}: {error.reason}") from error


def cache_name(url: str, digest: str) -> str:
    """The file name the tag's build gives a download in its cache."""
    return f"{digest[:16]}-{posixpath.basename(urlparse(url).path)}"


def fetch(source: Path, current: Path, rid: str, cache: Path, opener: Opener) -> list[str]:
    """Writes each gone input of the tag at `source` to `cache` from where `current` pins the same digest.
    Returns the names of the files it fetched."""
    moved_to = {digest: url for url, digest in host_pins(current, rid)}
    cache.mkdir(parents=True, exist_ok=True)
    fetched = []
    for url, digest in host_pins(source, rid):
        moved = moved_to.get(digest)
        if moved is None or moved == url or not gone(url, opener):
            continue
        with opener(urllib.request.Request(moved), 120) as response:
            data = response.read()
        if hashlib.sha256(data).hexdigest() != digest:
            raise SystemExit(f"{moved} does not hold the bytes {url} pins")
        (cache / cache_name(url, digest)).write_bytes(data)
        fetched.append(posixpath.basename(urlparse(url).path))
    return fetched


def open_url(request: urllib.request.Request, timeout: float) -> object:
    return urllib.request.urlopen(request, timeout=timeout)


def main(arguments: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--rid", required=True)
    parser.add_argument("--source", type=Path, required=True, help="the tag's checkout")
    parser.add_argument("--current", type=Path, required=True, help="a checkout with the current toolchain.json")
    parser.add_argument("--cache", type=Path, required=True, help="the tag build's download cache")
    options = parser.parse_args(arguments)
    for name in fetch(options.source, options.current, options.rid, options.cache, open_url):
        print(f"Fetched {name}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
