// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createGeneratedRawStrategy } from "./generated-raw-strategy.mjs";
import { createLocalExecutionComposition } from "./local-execution-composition.mjs";
import { createLocalRawLoader } from "./local-raw-loader.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { createSelectedArtifactStrategyResolver } from "./selected-artifact-strategy-resolver.mjs";

// The execution of one raw program, over the host generated for it.
export const createLocalGeneratedNetWasmExecution = program => options => createLocalExecutionComposition(
  options,
  ({ manifestPath }) => createSelectedArtifactStrategyResolver(
    "raw",
    createGeneratedRawStrategy({ loadArtifacts: createLocalRawLoader({ manifestPath }), program })),
  ({ consumerModules, stderr }) => ({ modules: consumerModules, output: createManagedExceptionOutput(stderr) }));
