// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What open() returns: the exports, close() and failure. Each export call says that the module ran.
export function createPageSurface({ close, exportNames, moduleRan, session }) {
  const surface = {};
  for (const name of exportNames) surface[name] = reportingRun(session.exports[name], moduleRan);
  surface.close = close;
  surface.failure = session.failure;
  return Object.freeze(surface);
}

function reportingRun(member, moduleRan) {
  if (typeof member !== "function") return member;
  return function (...parameters) {
    moduleRan();
    return member.apply(this, parameters);
  };
}
