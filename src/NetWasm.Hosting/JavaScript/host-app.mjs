// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Starts the app of one generated host from its compiled module and files, wherever those came from.

import { fillWithRandom, readSystemTime } from "./host-system-values.mjs";
import { assertSameInterface } from "./host-interface-check.mjs";
import { openHostSession } from "./host-session.mjs";
import { createTypeNameLoader } from "./host-type-names.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { readOpenOptions } from "./page-open-options.mjs";
import { createPageSurface } from "./page-surface.mjs";
import { consoleLine, createLineOutput, mergeVariables, readEnvironmentOverride } from "./session-options.mjs";

const noStackTraceNames = () => [];

// `program` is the generated module's, `modules` the app's own, `notify` what sends their notifications where the host
// does not have the page's onNotification, and `hostFiles` the file system of a program that uses one.
// `readStackTraceNames` and `readTypeNames` read the files of those names, for a build that publishes them.
export function createHostApp({ arguments: programArguments, environment, hostFiles, modules, notify, program,
  readStackTraceNames = noStackTraceNames, readTypeNames }) {
  const bindModules = program.createModules(modules, notify);

  // Checks what the app was given before anything is loaded, and returns the function that starts it.
  return function prepareApp(given) {
    const options = readOpenOptions(given);
    let open = true;
    // Undefined for a program whose collector never collects.
    let collection;
    const moduleRan = () => collection?.();
    const consumerModules = bindModules(options, () => open);
    const variables = mergeVariables(environment, readEnvironmentOverride(options.environment, "page session environment"));

    // `files` are the app's other files, by kind and by name, and `pieces` those the program may load later, with `load`,
    // which gives the compiled module of one.
    return async function startApp({ exports: exportNames, files, module, pieces }) {
      assertSameInterface(module, program);
      const stdout = createLineOutput(options.stdout ?? consoleLine("log"));
      const stderr = createLineOutput(options.stderr ?? consoleLine("error"));
      const typeNames = files.byKind.get("type-names");
      const stackTraceNames = files.byKind.get("stack-trace-names");
      const session = await openHostSession(program, module, {
        loadArtifacts: createTypeNameLoader(typeNames, readTypeNames),
        modules: consumerModules,
        observeImport: moduleRan,
        output: createManagedExceptionOutput(stderr.sink),
        pieceSource: { ...pieces, main: module },
        stackTraceSymbols: readStackTraceNames(stackTraceNames),
        symbolFiles: { typeNames, stackTraceNames },
        wasi: {
          arguments: programArguments,
          environment: variables,
          files: files.byName,
          hostFiles,
          modules: consumerModules,
          now: readSystemTime,
          random: fillWithRandom,
          stderr: stderr.sink.write,
          stdout: stdout.sink.write,
        },
      });
      session.failure.then(() => {
        open = false;
        stdout.flush();
        stderr.flush();
      });
      collection = program.createCollection?.(session);
      moduleRan();
      return createPageSurface({
        close: () => {
          open = false;
          return session.close();
        },
        exportNames, moduleRan, session,
      });
    };
  };
}
