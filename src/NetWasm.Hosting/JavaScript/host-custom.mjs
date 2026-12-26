// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The host for an app whose module and files the caller loads: it fetches nothing and checks no digests.

import { createHostAppFactory } from "./host-app.mjs";
import { isLazyPiece } from "./host-files.mjs";
import { readGivenFiles } from "./host-given-files.mjs";
import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { objectKind } from "./object-kind.mjs";
import { assertPlainDataObject } from "./plain-data-object.mjs";

const createHostApp = createHostAppFactory({
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});

const withoutPieces = appOptions => ({ appOptions });

// `exports` are the names of the app's exports, `files` the files it may ask for, `takePieceLoader` what a split app takes its
// loader from the options with, and the rest is createHostApp's.
export function createCustomHost({ exports, files, takePieceLoader = withoutPieces, ...app }) {
  const prepareApp = createHostApp(app);
  return async function createHost(module, options = {}) {
    if (objectKind(module) !== "WebAssembly.Module") {
      throw new TypeError("createHost() takes a compiled WebAssembly.Module. Compile the bytes first, with WebAssembly.compile().");
    }
    assertPlainDataObject(options, "createHost() options");
    const { readFile, ...others } = options;
    const { appOptions, loadPiece } = takePieceLoader(others, files);
    const startApp = prepareApp(appOptions);
    const started = files.filter(file => !isLazyPiece(file));
    return startApp({
      exports,
      files: await readGivenFiles(started, readFile),
      module,
      pieces: { files: files.filter(isLazyPiece), load: loadPiece },
    });
  };
}
