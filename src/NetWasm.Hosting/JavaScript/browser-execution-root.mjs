// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createBrowserArtifactStrategyRegistry } from "./browser-artifact-strategy-registry.mjs";
import { createBrowserExecutionComposition } from "./browser-execution-composition.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { prepareRawNetWasmInterop } from "./raw-interop-preparation.mjs";
// This host serves any program, so it loads the engine-stack probe a generated entry loads only for a program that
// checks the stack.
import "./engine-stack.mjs";

export function createBrowserNetWasmExecution(options) {
  return createBrowserExecutionComposition(
    options,
    value => {
      const registry = createBrowserArtifactStrategyRegistry({
        manifestUrl: value.manifestUrl,
        platform: componentPlatform(value.platform),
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

function componentPlatform(platform) {
  return Object.freeze({
    compileCoreModule: platform.compileCoreModule,
    createModuleUrl: platform.createModuleUrl,
    digest: platform.digest,
    fetch: platform.fetch,
    importModule: platform.importModule,
    revokeModuleUrl: platform.revokeModuleUrl,
  });
}
