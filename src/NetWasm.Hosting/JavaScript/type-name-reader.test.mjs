// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { createTypeNameLoader } from "./host-type-names.mjs";
import { createManagedExceptionTypeResolver } from "./managed-exception-type-resolver.mjs";
import { symbolSidecar, typeSymbol } from "./symbol-sidecar-reader.test.mjs";
import { readTypeNames } from "./type-name-reader.mjs";
import { readTypeSymbolArtifacts } from "./type-symbol-artifacts.mjs";

const bytes = text => new TextEncoder().encode(text);

test("the names are read by their type IDs", () => {
  const { types } = readTypeNames(bytes('{"5":"App.Broken","70":"App.Box<int>+Café"}'));
  assert.deepEqual([...types], [[5, { displayName: "App.Broken" }], [70, { displayName: "App.Box<int>+Café" }]]);
  assert.equal(readTypeNames(bytes("{}")).types.size, 0);
});

test("a file that is no object of names is refused, and its types read as their IDs", async () => {
  for (const text of ["", "{", "null", '{"5":7}', '{"5":null}', '{"5":{"displayName":"App"}}']) {
    assert.throws(() => readTypeNames(bytes(text)), text);
    const resolve = createManagedExceptionTypeResolver({ loadArtifacts: createTypeNameLoader(bytes(text), readTypeNames) });
    assert.equal(await resolve(5), null);
  }
});

test("the file is read only when an exception asks for a name, and once", async () => {
  let reads = 0;
  const loadArtifacts = createTypeNameLoader(bytes('{"5":"App.Broken"}'), names => { reads++; return readTypeNames(names); });
  const resolve = createManagedExceptionTypeResolver({ loadArtifacts });
  assert.equal(reads, 0);
  assert.deepEqual(await Promise.all([resolve(5), resolve(6)]), ["App.Broken", null]);
  assert.equal(reads, 1);
});

test("without a file or a reader there are no names, and names already read stay as they are", async () => {
  assert.deepEqual(await createTypeNameLoader(undefined, assert.fail)(), { typeSymbols: undefined });
  assert.deepEqual(await createTypeNameLoader(bytes("{}"))(), { typeSymbols: undefined });
  const read = { types: new Map() };
  assert.equal((await createTypeNameLoader(read, assert.fail)()).typeSymbols, read);
});

test("a deployment's sidecar is read for its host", async () => {
  assert.equal(await readTypeSymbolArtifacts(null), null);
  assert.equal(await readTypeSymbolArtifacts({}), null);
  const { typeSymbols } = await readTypeSymbolArtifacts({ typeSymbols: symbolSidecar(1, [typeSymbol(5, "App.Broken")]) });
  assert.equal(typeSymbols.types.get(5).displayName, "App.Broken");
  await assert.rejects(readTypeSymbolArtifacts({ typeSymbols: [1, 2] }), /sidecar/);
});
