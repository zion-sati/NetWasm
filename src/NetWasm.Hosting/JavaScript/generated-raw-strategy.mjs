// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { failedExecutionResult } from "./execution-result.mjs";
import { runHostCommand } from "./host-command-session.mjs";
import { assertSameInterface } from "./host-interface-check.mjs";
import { createRawAdapterLink } from "./raw-adapter-link.mjs";
import { readTypeSymbolArtifacts } from "./type-symbol-artifacts.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

// Runs a raw deployment in the host generated for its program. `prepareInterop` gives the app's modules and where
// reports of unhandled exceptions go.
export function createGeneratedRawStrategy({ loadArtifacts, program }) {
  return Object.freeze(async function executeGenerated({ artifacts, prepareInterop, providers, sharedReads, signal = null }) {
    const isCancelled = () => signal?.aborted === true;
    if (isCancelled()) return cancelledRun();
    let loaded;
    try {
      loaded = await loadArtifacts(Object.freeze(sharedReads === undefined
        ? { artifacts, signal }
        : { artifacts, sharedReads, signal }));
      assertSameInterface(loaded.module, program);
    } catch (cause) {
      if (isCancelled()) return cancelledRun();
      reportUnexpectedFailure("host.raw-load", cause);
      return failedExecutionResult("hostFailure", "instantiation", "host.raw-load",
        "The execution host could not load the raw deployment artifacts.", cause);
    }
    if (isCancelled()) return cancelledRun();

    const link = createRawAdapterLink({ adapter: loaded.adapter, providers });
    return runHostCommand(program, loaded.module, {
      ...prepareInterop({}),
      async instantiate(module, imports) {
        const instance = await WebAssembly.instantiate(module, imports);
        link.bindInstance(instance);
        return instance;
      },
      loadArtifacts: () => readTypeSymbolArtifacts(loaded.diagnosticArtifacts),
      pieceSource: { files: loaded.pieces, load: loaded.loadPiece, main: loaded.module },
      signal,
      stackTraceSymbols: loaded.stackTraceSymbols,
      symbolFiles: loaded.symbolFiles,
      wasi: link,
    });
  });
}

const cancelledRun = () => failedExecutionResult("callerCancellation", "instantiation", "caller.cancelled",
  "Raw execution was cancelled by the caller before guest entry.");
