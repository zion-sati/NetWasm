// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { mkdir, mkdtemp, readFile, rm, stat, symlink, utimes, writeFile } from "node:fs/promises";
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
    const [page, ahead, code, library] = ["index.html", "ahead.css", "Program.cs", "Library.cs"].map(name => path.join(root, name));
    for (const file of [page, ahead, code, library]) await writeFile(file, "text");
    await writeFile(`${site}.sources`, `${page}\n${ahead}\n`);
    // The library's compiler reads before the program's.
    const [libraryRead, codeRead] = ["library.compiling", "site.json.compiling"].map(name => path.join(root, name));
    await writeFile(`${site}.compiled`, `${codeRead}\n${libraryRead}\n`);
    await writeFile(codeRead, `${code}\n`);
    await writeFile(libraryRead, `${library}\n`);
    const at = async (file, seconds) => {
      const time = new Date(Date.now() + seconds * 1000);
      await utimes(file, time, time);
    };
    await at(`${site}.sources`, -10);
    await at(codeRead, -15);
    await at(libraryRead, -18);
    for (const file of [page, code, library]) await at(file, -20);
    await at(ahead, 3600);
    // During the build and after it. The build's end reads a page's file, which a step before that may have written.
    for (const time of [-12, -5]) {
      await writeFile(code, `${time}`);
      await at(code, time);
      assert.equal(await changedSource(site), code);
    }
    await at(code, -20);
    await at(library, -16);
    assert.equal(await changedSource(site), library);
    await at(library, -20);
    await at(page, -12);

    // dotnet watch sees C# that changes from now on. A file put back from elsewhere can be older than the one it replaces.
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

// The site of a project with one source for its compiler. A build writes its list and ends; what it leaves newer counts as changed.
async function withBuilds(action) {
  await withFolder(async (root, site) => {
    const [page, bundle, code] = ["index.html", "bundle.js", "Program.cs"].map(name => path.join(root, name));
    for (const file of [page, bundle, code]) await writeFile(file, "text");
    await writeFile(`${site}.compiled`, `${site}.compiling\n`);
    let seconds = -1000;
    const at = async (file, content) => {
      const time = new Date(Date.now() + ++seconds * 1000);
      if (content !== undefined) await writeFile(file, content);
      await utimes(file, time, time);
    };
    for (const file of [page, bundle, code]) await at(file);
    const build = async (during = () => {}) => {
      await writeFile(`${site}.compiling`, `${bundle}\n${code}\n`);
      await at(`${site}.compiling`);
      await during();
      await at(`${site}.sources`, `${page}\n`);
    };
    // What a build is asked for, or "waits" where the launcher only looks for a change from now on.
    const asks = async () => {
      let ended = "waits";
      const looking = changedSource(site).then(file => { ended = path.basename(file); });
      await delay(450);
      return [ended, looking];
    };
    // Ends a launcher that waits. The next build is after it.
    const change = async (looking, file = page) => {
      await writeFile(file, `${Date.now()}`);
      await looking;
      await at(file);
    };
    await action({ site, page, bundle, code, at, build, asks, change });
  });
}

test("a build that writes one of its own sources is not asked for again and again", async () => {
  await withBuilds(async ({ bundle, code, at, build, asks, change }) => {
    const writes = () => at(bundle, "bundled");
    await build(writes);
    assert.equal((await asks())[0], "bundle.js");
    for (let count = 0; count < 2; count++) {
      await build(writes);
      const [ended, looking] = await asks();
      assert.equal(ended, "waits");
      await change(looking);
    }

    // Another file, and then the same one with other content.
    await build(async () => { await writes(); await at(code, "saved"); });
    assert.equal((await asks())[0], "Program.cs");
    await build(() => at(bundle, "bundled again"));
    assert.equal((await asks())[0], "bundle.js");
    // Once a build has left it alone, the next change is its first.
    await build();
    const [ended, looking] = await asks();
    assert.equal(ended, "waits");
    await change(looking);
    await build(() => at(bundle, "bundled again"));
    assert.equal((await asks())[0], "bundle.js");
  });
});

test("a file that every build writes with other content is asked for a few times only", async () => {
  await withBuilds(async ({ bundle, code, at, build, asks, change }) => {
    let count = 0;
    for (; count < 5; count++) {
      await build(() => at(bundle, `bundle ${count}`));
      assert.equal((await asks())[0], "bundle.js");
    }
    await build(() => at(bundle, `bundle ${count}`));
    const [ended, looking] = await asks();
    assert.equal(ended, "waits");
    // One that changes from now on counts, whatever was asked for before.
    await change(looking, bundle);
    await build(async () => { await at(bundle, "one more"); await at(code, "saved"); });
    assert.equal((await asks())[0], "Program.cs");
  });
});

test("a list that no build writes again asks for one build", async () => {
  await withBuilds(async ({ site, code, at, build, asks, change }) => {
    await build();
    await at(code, "from an earlier session");
    assert.equal((await asks())[0], "Program.cs");
    // The build leaves the list of a library as it is where it does not build references.
    await at(`${site}.sources`);
    const [ended, looking] = await asks();
    assert.equal(ended, "waits");
    await change(looking);
    await at(`${site}.sources`);
    await at(code, "saved again");
    assert.equal((await asks())[0], "Program.cs");
  });
});

test("a file that cannot be read when a build ends is asked for", async () => {
  await withBuilds(async ({ code, at, build, asks }) => {
    // A folder in its place cannot be read as a file on any system.
    await build(async () => { await rm(code); await mkdir(code); await at(code); });
    assert.equal((await asks())[0], "Program.cs");
  });
});

test("a list of requests that cannot be read counts as none", async () => {
  await withBuilds(async ({ site, code, at, build, asks }) => {
    await build(() => at(code, "saved"));
    await writeFile(`${site}.asked`, "{");
    assert.equal((await asks())[0], "Program.cs");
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
