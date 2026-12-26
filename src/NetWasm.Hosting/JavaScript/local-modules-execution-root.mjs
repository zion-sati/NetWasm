// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createGeneratedRawStrategy } from "./generated-raw-strategy.mjs";
import { createLocalExecutionComposition } from "./local-execution-composition.mjs";
import { createLocalRawLoader } from "./local-raw-loader.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { createProjectModules, withProjectModules } from "./project-modules.mjs";
import { createSelectedArtifactStrategyResolver } from "./selected-artifact-strategy-resolver.mjs";

// The execution of one raw program whose project gives it JavaScript modules: local-generated-execution-root.mjs with
// those modules, in a file of its own so that a program without any does not carry their loading.
export const createLocalModulesNetWasmExecution = (program, imports) => options => createLocalExecutionComposition(
  options,
  ({ manifestPath }) => createSelectedArtifactStrategyResolver("raw", withProjectModules(
    createGeneratedRawStrategy({ loadArtifacts: createLocalRawLoader({ manifestPath }), program }),
    createProjectModules(imports))),
  ({ consumerModules, stderr }) => ({ modules: consumerModules, output: createManagedExceptionOutput(stderr) }));
