// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { mkdtemp, readFile, rm, stat, symlink, utimes, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import test from "node:test";

import { changedSource, repeatRequests, requestBuild } from "./netwasm-site-sources.mjs";

const delay = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));

async function withFolder(action) {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-sources-"));
  try {
    return await action(root, path.join(root, "site.json"));
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

test("the first source to change is the one named", async () => {
  await withFolder(async (root, site) => {
    const [page, archive, gone] = ["index.html", "sum.a", "gone.css"].map(name => path.join(root, name));
    await writeFile(page, "page");
    await writeFile(archive, "one");
    // A build lists a file once for each of its uses.
    await writeFile(`${site}.sources`, `${page}\r\n${archive}\n${page}\n${gone}\n`);
    let found;
    const looking = changedSource(site).then(file => { found = file; });
    // A file that is not there, before or after, is no change.
    await delay(500);
    assert.equal(found, undefined);
    await writeFile(archive, "two");
    await looking;
    assert.equal(found, archive);
  });
});

test("a file that changed between the build and now counts, but not one from a clock ahead", async () => {
  await withFolder(async (root, site) => {
    const [page, ahead, code] = ["index.html", "ahead.css", "Program.cs"].map(name => path.join(root, name));
    for (const file of [page, ahead, code]) await writeFile(file, "text");
    await writeFile(`${site}.sources`, `${page}\n${ahead}\n`);
    await writeFile(`${site}.compiled`, `${code}\n`);
    await writeFile(`${site}.compiling`, "");
    const at = async (file, seconds) => {
      const time = new Date(Date.now() + seconds * 1000);
      await utimes(file, time, time);
    };
    await at(`${site}.sources`, -10);
    await at(`${site}.compiling`, -15);
    for (const file of [page, code]) await at(file, -20);
    await at(ahead, 3600);
    // During the build and after it. The build's end reads a page's file, which a step before that may have written.
    for (const time of [-12, -5]) {
      await at(code, time);
      assert.equal(await changedSource(site), code);
    }
    await at(page, -12);

    // dotnet watch sees C# that changes from now on. A file put back from elsewhere can be older than the one it replaces.
    await at(code, -20);
    let found;
    const looking = changedSource(site).then(file => { found = file; });
    await delay(300);
    await at(code, 0);
    await delay(500);
    assert.equal(found, undefined);
    await at(page, -30);
    await looking;
    assert.equal(found, page);
  });
});

test("a site without a list has no source to wait for", async () => {
  await withFolder(async (root, site) => {
    assert.equal(await changedSource(site), null);
    await writeFile(`${site}.sources`, "\n");
    assert.equal(await changedSource(site), null);
  });
});

test("a request is written again until a build deletes it", async () => {
  await withFolder(async (root, site) => {
    const request = `${site}.request`;
    const stop = repeatRequests(site, 50);
    try {
      await delay(120);
      await requestBuild(site);
      for (const end = Date.now() + 10000; (await stat(request)).size < 12 && Date.now() < end; await delay(5));
      assert.equal(await readFile(request, "utf8"), "again\nagain\n");
      await rm(request);
      await delay(400);
      await assert.rejects(stat(request), { code: "ENOENT" });
    } finally {
      stop();
    }
  });
});

test("a request that cannot be written does no harm", { skip: process.platform !== "linux" }, async () => {
  await withFolder(async (root, site) => {
    // It opens, and every write to it fails as on a full disk. An error nobody handles would fail the test.
    await symlink("/dev/full", `${site}.request`);
    const stop = repeatRequests(site, 10);
    await delay(100);
    stop();
    await delay(50);
  });
});

test("a request that no build takes is not written for ever", async () => {
  await withFolder(async (root, site) => {
    const request = `${site}.request`;
    await requestBuild(site);
    // Two servers write no more often than one does.
    const stops = [repeatRequests(site, 10), repeatRequests(site, 10)];
    try {
      for (const end = Date.now() + 10000; (await stat(request)).size < 30 && Date.now() < end; await delay(20));
      const { size, mtimeMs } = await stat(request);
      assert.equal(size, 30);
      await delay(700);
      assert.equal((await stat(request)).mtimeMs, mtimeMs);
      // The next request starts again.
      await requestBuild(site);
      for (const end = Date.now() + 10000; (await stat(request)).size === 0 && Date.now() < end; await delay(5));
      assert.notEqual((await stat(request)).size, 0);
    } finally {
      for (const stop of stops) stop();
    }
  });
});
