// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// dotnet watch builds again when C# changes, but not for a page's HTML, scripts and styles or a native library. It does
// build, with its own options, when the program it runs ends by itself and any file it knows changes after that. So the
// launcher ends when one of these files changes, and leaves a request: a file that the SDK names to dotnet watch, that
// the session's server writes again in case dotnet watch was not there to see it, and that the build deletes.

import { createHash } from "node:crypto";
import { open, readFile, rm, stat, writeFile } from "node:fs/promises";
import { setTimeout as delay } from "node:timers/promises";

// All are beside the site's map. Under dotnet watch, a build writes the first two last. The first has a line for each file.
const sourcesPath = site => `${site}.sources`;
// The second has a line for the site's project and each one it references: a list of what that project's C# compiler read,
// written right before. A file that is newer than the list changed while the rest of the build ran.
const compiledPath = site => `${site}.compiled`;
// The files that builds were asked for because they had changed during the one before, as long as each new build finds them
// changed again. The launcher ends with each request, so it can't remember them.
const askedPath = site => `${site}.asked`;
const requestPath = site => `${site}.request`;
// What the project's C# compiler was about to read, written right before.
export const compilingPath = site => `${site}.compiling`;
// Why the session's server needs a build, after a time that makes each one another file.
export const neededPath = site => `${site}.needed`;
// While this file is there, each build makes the site's modules whole. A change of it asks for such a build.
export const wholePath = site => `${site}.whole`;
const interval = 200;
const line = "again\n";
const mostTimes = 5;
const mostBuilds = 5;

const readList = async path => (await readFile(path, "utf8").catch(() => "")).split(/\r?\n/u).filter(line => line !== "");
const readTime = path => stat(path).then(({ mtimeMs }) => mtimeMs, () => 0);

const readAsked = async site => {
  try {
    return new Map(Object.entries(JSON.parse(await readFile(askedPath(site), "utf8"))));
  } catch {
    return new Map();
  }
};
const readDigest = path => readFile(path).then(content => createHash("sha256").update(content).digest("hex"), () => "");

// The first of these files that a build has to be asked for. A build may write one of its own sources after the compiler has read
// it, and may not write a list again. It would leave the file as it is, newer than its list, for ever. So a file is asked for again
// only with other content, and one that every build writes anew a few times only.
async function fileToAskFor(site, late) {
  const asked = await readAsked(site);
  const again = {};
  let next;
  for (const file of late) {
    // No content has the digest null, not even that of a file that cannot be read now.
    const before = asked.get(file) ?? { digest: null, builds: 0 };
    const digest = await readDigest(file);
    const asks = next === undefined && digest !== before.digest && before.builds < mostBuilds;
    again[file] = asks ? { digest, builds: before.builds + 1 } : before;
    if (asks) next = file;
  }
  if (late.size === 0) await rm(askedPath(site), { force: true });
  else await writeFile(askedPath(site), JSON.stringify(again));
  return next;
}

// The first of the site's sources to change since its build, or null at once for a site without a list of them. dotnet
// watch sees a C# file change, except during a build and for a moment after it: those count only if they changed by now, unless
// neither it nor the session's server sees them. The signal ends the wait.
export async function changedSource(site, unseen = [], signal = undefined) {
  const sources = await readList(sourcesPath(site));
  if (sources.length === 0) return null;
  const compiled = await Promise.all((await readList(compiledPath(site))).map(async list => [await readList(list), list]));
  const times = new Map();
  const late = new Set();
  const watched = [...sources, wholePath(site), neededPath(site)];
  for (const [files, built] of [[watched, sourcesPath(site)], ...compiled]) {
    const read = await readTime(built);
    for (const file of files) {
      const time = await readTime(file);
      // A file from a clock that is ahead would be newer than every build.
      if (time > read && time <= Date.now()) late.add(file);
      times.set(file, time);
    }
  }
  const next = await fileToAskFor(site, late);
  if (next !== undefined) return next;
  for (;;) {
    await delay(interval, undefined, { signal });
    for (const file of [...watched, ...late, ...unseen]) {
      const time = await readTime(file);
      if (!times.has(file)) times.set(file, time);
      if (time !== 0 && time !== times.get(file)) return file;
    }
  }
}

export const requestBuild = site => writeFile(requestPath(site), "");
export const withdrawRequest = site => rm(requestPath(site), { force: true });

// Writes a request again, in the session's server, until a build deletes it. A project that does not load has no build that
// could, so each request is written a few times only, with longer and longer pauses. The file has a line for each time, so
// that holds for every server there is. Gives back how to stop.
export function repeatRequests(site, pause = interval) {
  const path = requestPath(site);
  const writeAgain = async () => {
    const { size, mtimeMs } = await stat(path);
    const times = size / line.length;
    if (times >= mostTimes || Date.now() - mtimeMs < pause * 2 ** times) return;
    // Opened to be read and written, a file that is gone stays gone.
    const file = await open(path, "r+");
    try {
      await file.write(line, size);
    } finally {
      await file.close();
    }
  };
  // Mostly there is no request. One that cannot be written, on a full disk, is only not repeated.
  const timer = setInterval(() => writeAgain().catch(() => {}), pause);
  return () => clearInterval(timer);
}
