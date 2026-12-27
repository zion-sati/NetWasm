// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// dotnet watch builds again when C# changes, but not for a page's HTML, scripts and styles or a native library. It does
// build, with its own options, when the program it runs ends by itself and any file it knows changes after that. So the
// launcher ends when one of these files changes, and leaves a request: a file that the SDK names to dotnet watch, that
// the session's server writes again in case dotnet watch was not there to see it, and that the build deletes.

import { open, readFile, stat, writeFile } from "node:fs/promises";
import { setTimeout as delay } from "node:timers/promises";

// All are beside the site's map. Under dotnet watch, a build writes the first two last, with a line for each source file.
const sourcesPath = site => `${site}.sources`;
const compiledPath = site => `${site}.compiled`;
// Written before the C# compiler reads the sources: one that changes while the rest of the build runs is not in it.
const compilingPath = site => `${site}.compiling`;
const requestPath = site => `${site}.request`;
// While this file is there, each build makes the site's modules whole. A change of it asks for such a build.
export const wholePath = site => `${site}.whole`;
const interval = 200;
const line = "again\n";
const mostTimes = 5;

const readList = async path => (await readFile(path, "utf8").catch(() => "")).split(/\r?\n/u).filter(line => line !== "");
const readTime = path => stat(path).then(({ mtimeMs }) => mtimeMs, () => 0);

// The first of the site's sources to change since its build, or null at once for a site without a list of them. dotnet
// watch sees a C# file change, except during a build and for a moment after it: those count only if they changed by now.
export async function changedSource(site) {
  const sources = await readList(sourcesPath(site));
  if (sources.length === 0) return null;
  const times = new Map();
  const watched = [...sources, wholePath(site)];
  for (const [files, built] of [[watched, sourcesPath(site)], [await readList(compiledPath(site)), compilingPath(site)]]) {
    const read = await readTime(built);
    for (const file of files) {
      const time = await readTime(file);
      // A file from a clock that is ahead would be newer than every build.
      if (time > read && time <= Date.now()) return file;
      times.set(file, time);
    }
  }
  for (;;) {
    await delay(interval);
    for (const file of watched) {
      const time = await readTime(file);
      if (time !== 0 && time !== times.get(file)) return file;
    }
  }
}

export const requestBuild = site => writeFile(requestPath(site), "");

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
