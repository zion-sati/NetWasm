// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { _setFileData, preopens } from "@bytecodealliance/preview3-shim/filesystem";

_setFileData({ dir: { "notes.txt": { source: "hello" } } });

export const { getDirectories } = preopens;
