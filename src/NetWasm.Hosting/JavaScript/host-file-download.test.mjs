// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import test from "node:test";
import { createDigestDownload } from "./host-file-digest.mjs";
import { createIntegrityDownload } from "./host-file-integrity.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const url = "https://example.test/App.wasm";
const content = Uint8Array.of(1, 2, 3);
const other = Uint8Array.of(9);
const digest = (bytes, encoding) => createHash("sha256").update(bytes).digest(encoding);
const file = { name: "App.wasm", sha256: digest(content, "hex"), url };

// A server's answers in turn, over a fetch that checks the digest it is given as a browser's does: with one error for every
// failure. An answer is the file's bytes, a status without a file, or null for a connection that failed.
function browser(...answers) {
  const asked = [];
  const fetch = async (address, init) => {
    assert.equal(address, url);
    asked.push(init?.integrity);
    const answer = answers.shift();
    const bytes = answer instanceof Uint8Array ? answer : new Uint8Array();
    if (answer === null || init?.integrity !== undefined && init.integrity !== `sha256-${digest(bytes, "base64")}`) {
      throw new TypeError("Failed to fetch");
    }
    return new Response(bytes, { status: typeof answer === "number" ? answer : 200 });
  };
  return { asked, fetch };
}

const downloads = [
  ["the host", createDigestDownload((algorithm, bytes) => crypto.subtle.digest(algorithm, bytes))],
  ["the browser", createIntegrityDownload],
];

for (const [checker, createDownload] of downloads) {
  test(`${checker} accepts the build's file and names any other`, async () => {
    assert.deepEqual(await createDownload(browser(content).fetch)(file), content);
    await assert.rejects(createDownload(browser(other, other, other).fetch)(file), error =>
      error instanceof NetWasmHostError && /^App\.wasm is not the file this build published/.test(error.message));
  });

  test(`${checker} names a file the server does not have`, async () => {
    await assert.rejects(createDownload(browser(404, 404).fetch)(file),
      { name: "NetWasmHostError", message: "App.wasm could not be downloaded (HTTP status 404)" });
  });

  test(`${checker} passes a failed connection on`, async () => {
    await assert.rejects(createDownload(browser(null, null).fetch)(file), { name: "TypeError", message: "Failed to fetch" });
  });
}

const integrity = `sha256-${digest(content, "base64")}`;

test("the browser is asked once for a good file", async () => {
  const { asked, fetch } = browser(content);
  await createIntegrityDownload(fetch)(file);
  assert.deepEqual(asked, [integrity]);
});

test("a file that came without its check is never used", async () => {
  // Only the unchecked request brings the build's file.
  const { asked, fetch } = browser(other, content, other);
  await assert.rejects(createIntegrityDownload(fetch)(file), /not the file this build published/);
  assert.deepEqual(asked, [integrity, undefined, integrity]);
});

test("a connection that failed for a moment does not blame the build", async () => {
  const { asked, fetch } = browser(null, content, content);
  assert.deepEqual(await createIntegrityDownload(fetch)(file), content);
  assert.deepEqual(asked, [integrity, undefined, integrity]);
});

test("a real fetch checks the digest it is given", async () => {
  const address = `data:application/wasm;base64,${Buffer.from(content).toString("base64")}`;
  const download = createIntegrityDownload(fetch);
  assert.deepEqual(await download({ ...file, url: address }), content);
  await assert.rejects(download({ ...file, sha256: digest(other, "hex"), url: address }), /not the file this build published/);
});
