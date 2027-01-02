// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A small program for the tests of the hosts that start one: its functions are the test's.

import { createProgramEvents } from "./host-program-events.mjs";
import { createProgramModules } from "./host-program-modules.mjs";

const interfaceId = "test-interface";

// The module of host-session.test.mjs, with the interface id a build adds.
const code = Buffer.from("AGFzbQEAAAABFARgAABgAAF/YAN/f38Bf2ABfwF/AlEGBHRlc3QKaW5pdGlhbGl6ZQAABHRlc3QDcnVuAAEEdGVzdAZyZXN1bWUAAgR0ZXN0BGlkbGUAAQR0ZXN0BXF1aWV0AAEEdGVzdARjYWxsAAMDAgEABQMBAAEHiwEIDWNtMzJwMl9tZW1vcnkCAAR0cmFwAAYRY20zMnAyX2luaXRpYWxpemUAABJuZXR3YXNtLmV2ZW50cy5ydW4AARduZXR3YXNtLmV2ZW50cy5jYWxsYmFjawACEWNvbGxlY3Rfd2hlbl9pZGxlAAMSY29sbGVjdF93aGVuX3F1aWV0AAQEY2FsbAAFCgUBAwAACwA0BG5hbWUBLQYACmluaXRpYWxpemUBA3J1bgIGcmVzdW1lAwRpZGxlBAVxdWlldAUEY2FsbA==", "base64");
export const withInterfaceId = id => {
  const name = Buffer.from("netwasm.interface");
  const payload = Buffer.concat([Buffer.of(name.length), name, Buffer.from(id)]);
  return Buffer.concat([code, Buffer.of(0, payload.length), payload]);
};
export const moduleBytes = withInterfaceId(interfaceId);
export const moduleWithoutId = code;

// `call` is what the program's one export runs, `createCollection` the generated module's, and `seen` gets what the host gave the
// program.
export function createTestProgram({ call = value => value, collectors = {}, createCollection, seen = {} } = {}) {
  return {
    interfaceId, createCollection,
    createEvents: createProgramEvents, initializeExport: "cm32p2_initialize", memoryExport: "cm32p2_memory", stringLengthOffset: 4, stringDataOffset: 8,
    createModules: createProgramModules,
    browserFeatures: [],
    createImports(host, context) {
      Object.assign(seen, { host, context });
      const idle = collectors.idle ?? (() => 0);
      return { test: { initialize() {}, run: () => 0, resume: () => 0, idle, quiet: () => 0, call: value => call(value, seen) } };
    },
    createWasiImports(host, wasi) {
      seen.wasi = wasi;
      return {};
    },
    createExports: host => ({
      call(value) {
        host.assertAvailable();
        try { return host.exports.call(value); } finally { host.turn(); }
      },
    }),
  };
}
