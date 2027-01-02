// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// After an edit under dotnet watch, a site keeps the program's module of an earlier build, with the patch a program that
// starts from it needs beside it. NetWasm's own hosts say in the module's address that they apply that patch. Whoever does
// not say so waits here for a build with the whole module, and every build of the session makes it whole from then on.

import { rm, stat, writeFile } from "node:fs/promises";
import { setTimeout as delay } from "node:timers/promises";
import { wholePath } from "./netwasm-site-sources.mjs";

const patchSuffix = ".load.wasm";
const interval = 100;
const longestWait = 300_000;

// A module lacks edits while its patch is there. The site may name the patch before the first edit makes it.
const lacksEdits = async (files, path) => files.has(path + patchSuffix) && await stat(files.get(path + patchSuffix)).then(() => true, () => false);

// Whether a request is for a module that lacks edits, by someone who does not say that they can add them.
export const needsWholeModule = async (files, path, query) => !query.has("load-patch") && await lacksEdits(files, path);

// Whether a request may start a build. A browser says where a page's request comes from, and another site's page cannot use the
// module; other clients say nothing.
export const mayAskForBuild = ({ "sec-fetch-site": from }) => from === undefined || from === "same-origin" || from === "none";

// For a session that starts.
export const forgetWholeModules = site => rm(wholePath(site), { force: true });

// Waits until the site, whose files each build replaces, has the module whole; gives back whether it came. A build that was
// under way may not have seen the first request, so each one that leaves the module as it was is asked again. Where no build can
// be asked for, as on a full disk, none comes. The patch goes while a build still writes the rest of the site, so only a site that
// was read again counts.
export async function waitForWholeModule(site, path, { ended = () => false, wait = longestWait } = {}) {
  let asked;
  for (const end = Date.now() + wait; ; await delay(interval)) {
    const { files } = site;
    if (asked !== files && !await lacksEdits(files, path)) return true;
    if (ended() || Date.now() >= end) return false;
    if (asked === files) continue;
    asked = files;
    if (!await writeFile(wholePath(site.path), path).then(() => true, () => false)) return false;
  }
}
