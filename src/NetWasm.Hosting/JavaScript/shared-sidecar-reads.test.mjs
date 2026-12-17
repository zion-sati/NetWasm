// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createSharedSidecarReads, shareSidecarReads } from "./shared-sidecar-reads.mjs";

const typeSymbols = Object.freeze({
  role: "type-symbols",
  relativePath: "App.wasm.type-symbols",
  sha256: "a".repeat(64),
});
const methodSymbols = Object.freeze({
  role: "method-symbols",
  relativePath: "App.wasm.method-symbols",
  sha256: "b".repeat(64),
});
const application = Object.freeze({ role: "application", relativePath: "App.wasm", sha256: "c".repeat(64) });

function countingReader(read = artifact => new Uint8Array([artifact.relativePath.length])) {
  const counts = new Map();
  return {
    counts,
    async readArtifact(artifact, signal) {
      counts.set(artifact.relativePath, (counts.get(artifact.relativePath) ?? 0) + 1);
      return read(artifact, signal);
    },
  };
}

// Issue 390: the loader and the sidecar mount both need each symbols file, in either order; one startup reads it once.
test("one startup reads each symbols file once, whichever consumer asks first", async () => {
  const transport = countingReader();
  const shared = createSharedSidecarReads();
  const loader = shared.wrap(transport.readArtifact);
  const mount = shared.wrap(transport.readArtifact);

  const [loaded, mounted] = await Promise.all([loader(typeSymbols, null), mount(typeSymbols, null)]);
  await mount(methodSymbols, null);
  await loader(methodSymbols, null);

  assert.equal(transport.counts.get(typeSymbols.relativePath), 1);
  assert.equal(transport.counts.get(methodSymbols.relativePath), 1);
  assert.deepEqual(loaded, mounted);
});

test("each consumer gets its own copy of the bytes", async () => {
  const shared = createSharedSidecarReads();
  const read = shared.wrap(countingReader(() => new Uint8Array([1, 2, 3])).readArtifact);

  const first = await read(typeSymbols, null);
  first[0] = 9;
  const second = await read(typeSymbols, null);

  assert.deepEqual([...second], [1, 2, 3]);
  assert.notEqual(first.buffer, second.buffer);
});

test("other artifacts are read every time", async () => {
  const transport = countingReader();
  const read = createSharedSidecarReads().wrap(transport.readArtifact);

  await read(application, null);
  await read(application, null);

  assert.equal(transport.counts.get(application.relativePath), 2);
});

test("a symbols file of another digest is another read", async () => {
  const transport = countingReader();
  const read = createSharedSidecarReads().wrap(transport.readArtifact);

  await read(typeSymbols, null);
  await read(Object.freeze({ ...typeSymbols, sha256: "d".repeat(64) }), null);

  assert.equal(transport.counts.get(typeSymbols.relativePath), 2);
});

// A deployment that lists a symbols file it does not serve (issue 390): one request, and both consumers see it fail.
test("a failed read is shared, so a missing file is requested once in a startup", async () => {
  let failures = 1;
  const transport = countingReader(() => {
    if (failures-- > 0) throw new Error("not found");
    return new Uint8Array([7]);
  });
  const read = createSharedSidecarReads().wrap(transport.readArtifact);

  await assert.rejects(read(typeSymbols, null), /not found/u);
  await assert.rejects(read(typeSymbols, null), /not found/u);
  assert.equal(transport.counts.get(typeSymbols.relativePath), 1);

  // The next startup has its own reads.
  assert.deepEqual([...await createSharedSidecarReads().wrap(transport.readArtifact)(typeSymbols, null)], [7]);
  assert.equal(transport.counts.get(typeSymbols.relativePath), 2);
});

test("a reader's signal reaches the transport", async () => {
  const signal = new AbortController().signal;
  let seen;
  const read = createSharedSidecarReads().wrap(async (_artifact, value) => {
    seen = value;
    return new Uint8Array(0);
  });

  await read(typeSymbols, signal);

  assert.equal(seen, signal);
});

test("bytes that are not a Uint8Array reach the consumer unchanged, which rejects them", async () => {
  const value = new ArrayBuffer(1);
  const read = createSharedSidecarReads().wrap(async () => value);

  assert.equal(await read(typeSymbols, null), value);
});

test("a startup without shared reads uses the transport's reader", () => {
  const readArtifact = async () => new Uint8Array(0);

  assert.equal(shareSidecarReads(undefined, readArtifact), readArtifact);
  assert.equal(shareSidecarReads(null, readArtifact), readArtifact);
  assert.notEqual(shareSidecarReads(createSharedSidecarReads(), readArtifact), readArtifact);
});

test("rejects invalid shared reads and readers", () => {
  const readArtifact = async () => new Uint8Array(0);

  assert.throws(() => shareSidecarReads({}, readArtifact), /shared sidecar reads are invalid/u);
  assert.throws(() => shareSidecarReads("shared", readArtifact), /shared sidecar reads are invalid/u);
  assert.throws(() => createSharedSidecarReads().wrap(null), /need an artifact reader/u);
});
