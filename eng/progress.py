# Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
# SPDX-License-Identifier: MIT

"""Says how far a script is that does many things of one kind, side by side or in turn."""

from __future__ import annotations

import threading
import time


def spell_time(seconds: float) -> str:
    minutes, rest = divmod(int(seconds), 60)
    return f"{minutes}m{rest:02}s"


class Progress:
    def __init__(self, total: int):
        self._total = total
        self._finished = 0
        self._began = time.monotonic()
        self._lock = threading.Lock()

    def finish(self, name: str, seconds: float, result: str = "done") -> None:
        """One of them ended. Printed at once, also where the output is no terminal."""
        with self._lock:
            self._finished += 1
            print(f"[{self._finished}/{self._total}] {name}: {result} after {spell_time(seconds)} "
                  f"({spell_time(time.monotonic() - self._began)} so far)", flush=True)
