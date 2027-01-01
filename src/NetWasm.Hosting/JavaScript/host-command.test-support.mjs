// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Small command programs for the tests of the host that runs them: their functions are the test's.

import { createProgramModules } from "./host-program-modules.mjs";

const module = base64 => Buffer.from(base64, "base64");
// A synchronous Main that returns an exit code, with a build's interface id, one that returns nothing, and an
// asynchronous one.
export const commandModules = {
  code: module("AGFzbQEAAAABCQJgAX8Bf2AAAAIMAQR0ZXN0A3J1bgAAAwMCAAEFAwEAAQcwAw1jbTMycDJfbWVtb3J5AgADcnVuAAEWZXhjZXB0aW9uX2NsZWFyX2FjdGl2ZQACCgsCBgAgABAACwIACwAgEW5ldHdhc20uaW50ZXJmYWNldGVzdC1pbnRlcmZhY2UACwRuYW1lAQQBAAFy"),
  nothing: module("AGFzbQEAAAABCAJgAX8AYAAAAgwBBHRlc3QDcnVuAAADAwIAAQUDAQABBzADDWNtMzJwMl9tZW1vcnkCAANydW4AARZleGNlcHRpb25fY2xlYXJfYWN0aXZlAAIKCwIGACAAEAALAgALAAsEbmFtZQEEAQABcg=="),
  asynchronous: module("AGFzbQEAAAABFARgAX8Bf2ADf39/AX9gAAF/YAAAAiYDBHRlc3QDcnVuAAAEdGVzdAZyZXN1bWUAAQR0ZXN0BGNvZGUAAgMFBAABAgMFAwEAAQdjBQ1jbTMycDJfbWVtb3J5AgADcnVuAAMWbmV0d2FzbS5lbnRyeS5jYWxsYmFjawAEF25ldHdhc20uZW50cnkuZXhpdF9jb2RlAAUWZXhjZXB0aW9uX2NsZWFyX2FjdGl2ZQAGChsEBgAgABAACwoAIAAgASACEAELBAAQAgsCAAsAEQRuYW1lAQoDAAFyAQFjAgF4"),
  // Also with the reallocator a raw adapter calls.
  adapted: module("AGFzbQEAAAABHAVgAX8Bf2ADf39/AX9gAAF/YAR/f39/AX9gAAACJgMEdGVzdANydW4AAAR0ZXN0BnJlc3VtZQABBHRlc3QEY29kZQACAwYFAwABAgQFAwEAAQd0Bg1jbTMycDJfbWVtb3J5AgAOY20zMnAyX3JlYWxsb2MAAwNydW4ABBZuZXR3YXNtLmVudHJ5LmNhbGxiYWNrAAUXbmV0d2FzbS5lbnRyeS5leGl0X2NvZGUABhZleGNlcHRpb25fY2xlYXJfYWN0aXZlAAcKIQUFAEHAAAsGACAAEAALCgAgACABIAIQAQsEABACCwIACwAgEW5ldHdhc20uaW50ZXJmYWNldGVzdC1pbnRlcmZhY2UAEQRuYW1lAQoDAAFyAQFjAgF4"),
};

// `functions` are the module's, each given the host first, and `seen` gets what the host gave the program.
export function createTestCommand({ functions, seen }) {
  return {
    interfaceId: "test-interface",
    memoryExport: "cm32p2_memory", startArgument: 0, stringLengthOffset: 4, stringDataOffset: 8,
    createModules: createProgramModules,
    browserFeatures: [],
    createImports(host, context) {
      Object.assign(seen, { host, context });
      const imports = {};
      for (const name of ["run", "resume", "code"]) imports[name] = (...values) => functions[name](host, ...values);
      return { test: imports };
    },
    createWasiImports(host, wasi) {
      seen.wasi = wasi;
      return {};
    },
    createExports: () => ({}),
  };
}

// Runs an action with console.error's calls collected, which it returns with the action's result.
export async function collectingErrors(action) {
  const { error } = console;
  const errors = [];
  console.error = (...values) => errors.push(values);
  try { return { result: await action(), errors }; } finally { console.error = error; }
}
