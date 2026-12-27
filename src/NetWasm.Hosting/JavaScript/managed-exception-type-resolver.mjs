// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { loadAndValidateArtifacts } from "./managed-exception-reporter.mjs";

export function createManagedExceptionTypeResolver({ loadArtifacts }) {
  if (typeof loadArtifacts !== "function") {
    throw new TypeError("managed exception artifact loader is required");
  }
  let artifacts;
  return Object.freeze(async function resolve(typeId) {
    if (!Number.isSafeInteger(typeId) || typeId <= 0 || typeId > 0x7fffffff) {
      throw new TypeError("managed exception type ID is invalid");
    }
    artifacts ??= loadAndValidateArtifacts(loadArtifacts).catch(() => null);
    const loaded = await artifacts;
    // Optional/missing diagnostic artifacts must not erase the original payload.
    const type = loaded?.types.get(typeId) ?? await loaded?.findAddedType?.(typeId);
    return type?.displayName ?? null;
  });
}
