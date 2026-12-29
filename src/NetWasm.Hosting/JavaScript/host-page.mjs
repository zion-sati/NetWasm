// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Opens the sessions of one generated host: a page's, or those of Node.js code that imports it.

import { createHostAppFactory } from "./host-app.mjs";
import { createHostFileReader, isLazyPiece, loadHostFiles } from "./host-files.mjs";
import { createPrefetchedFetch } from "./prefetched-fetch.mjs";

// `platform` is what the host runs on: compile, which gets the browser features the program needs too, digest, fetch, and
// the timers of createHostAppFactory. A host whose
// program takes edits loads its files in its own way.
export function createHostPageFactory({ compile: compileFor, digest, fetch, loadFiles = loadHostFiles, ...timers }) {
  const createHostApp = createHostAppFactory(timers);
  // `app` is createHostApp's, and `baseUrl` where the app's files are published.
  return function createHostPage({ baseUrl, ...app }) {
    const prepareApp = createHostApp(app);
    const compile = bytes => compileFor(bytes, app.program.browserFeatures);

    // `files` are the build's, and `prefetched` the responses the generated module already asked for.
    return async function openPage({ exports, files, options, prefetched = new Map() }) {
      const startApp = prepareApp(options);
      const read = createHostFileReader({ baseUrl, digest, fetch: createPrefetchedFetch({ fetch, responses: prefetched }) });
      return startApp({
        exports,
        ...await loadFiles(files, { baseUrl, compile, read }),
        pieces: { files: files.filter(isLazyPiece), load: file => read(file).then(compile) },
      });
    };
  };
}
