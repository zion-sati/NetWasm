// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createLocalArtifactStrategyRegistry } from "./local-artifact-strategy-registry.mjs";
import { createLocalExecutionComposition } from "./local-execution-composition.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { prepareRawNetWasmInterop } from "./raw-interop-preparation.mjs";
// This host serves any program, so it loads the engine-stack probe a generated entry loads only for a program that
// checks the stack.
import "./engine-stack.mjs";

export function createLocalNetWasmExecution(options) {
  return createLocalExecutionComposition(
    options,
    value => {
      const registry = createLocalArtifactStrategyRegistry({
        manifestPath: value.manifestPath,
      });
      return kind => registry.resolve(kind);
    },
    ({ consumerModules, diagnosticArtifacts, manifest, stackTraceSymbols, stderr, observeAsyncCompletion, assertAsyncDeliveryAvailable }) => prepareRawNetWasmInterop({
      observeAsyncCompletion,
      assertAsyncDeliveryAvailable,
      consumerModules,
      diagnosticArtifacts,
      manifest,
      runtimeModules: Object.freeze(Object.create(null)),
      stackTraceSymbols,
      managedExceptionReporting: createManagedExceptionOutput(stderr),
    }));
}
