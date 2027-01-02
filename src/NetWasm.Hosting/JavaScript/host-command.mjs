// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Runs the command program of one generated host, once for each call of its run().

import { failedExecutionResult } from "./own-execution-result.mjs";
import { readCommandRunOptions } from "./command-run-options.mjs";
import { runHostCommand } from "./host-command-session.mjs";
import { createHostFileReader, isLazyPiece, loadHostFiles } from "./host-files.mjs";
import { assertSameInterface } from "./host-interface-check.mjs";
import { fillWithRandom, readSystemTime } from "./host-system-values.mjs";
import { createTypeNameLoader } from "./host-type-names.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { consoleLine, createLineOutput, mergeVariables } from "./session-options.mjs";
import { reportUnexpectedFailure } from "./unexpected-failure.mjs";

const noStackTraceNames = () => [];

// `platform` is what the host runs on: compile, which gets the browser features the program needs too, fetch, and
// createDownload, which makes a checked download of a fetch.
export function createHostCommandFactory({ compile: compileFor, createDownload, fetch }) {
  // `program` is the generated module's, `files` the build's, published at `baseUrl`, `modules` the app's own, and
  // `hostFiles` the file system of a program that uses one. `readStackTraceNames` and `readTypeNames`
  // read the files of those names, for a build that publishes them. The first of the arguments is the program's name.
  return function createHostCommand({ arguments: [programName, ...programArguments], baseUrl, environment, files, hostFiles,
    modules, program, readStackTraceNames = noStackTraceNames, readTypeNames }) {
    const read = createHostFileReader({ baseUrl, download: createDownload(fetch) });
    const compile = bytes => compileFor(bytes, program.browserFeatures);

    return async function run(given) {
      const options = readCommandRunOptions(given);
      const variables = mergeVariables(environment, options.environment);
      const stdout = createLineOutput(options.stdout ?? consoleLine("log"));
      const stderr = createLineOutput(options.stderr ?? consoleLine("error"));
      // A command has nobody to notify.
      const bound = program.createModules(modules, () => {})({});
      const isCancelled = () => options.signal?.aborted === true;

      if (isCancelled()) return cancelledRun();
      let loaded;
      try {
        loaded = await loadHostFiles(files, { compile, read });
        assertSameInterface(loaded.module, program);
      } catch (cause) {
        if (isCancelled()) return cancelledRun();
        reportUnexpectedFailure("host.raw-load", cause);
        return failedExecutionResult("hostFailure", "instantiation", "host.raw-load",
          "The execution host could not load the raw deployment artifacts.", cause);
      }
      if (isCancelled()) return cancelledRun();

      const typeNames = loaded.files.byKind.get("type-names");
      const stackTraceNames = loaded.files.byKind.get("stack-trace-names");
      try {
        return await runHostCommand(program, loaded.module, {
          instantiate: WebAssembly.instantiate,
          loadArtifacts: createTypeNameLoader(typeNames, readTypeNames),
          modules: bound,
          output: createManagedExceptionOutput(stderr.sink),
          pieceSource: { files: files.filter(isLazyPiece), load: file => read(file).then(compile), main: loaded.module },
          signal: options.signal,
          stackTraceSymbols: readStackTraceNames(stackTraceNames),
          symbolFiles: { typeNames, stackTraceNames },
          wasi: {
            arguments: [programName, ...options.arguments ?? programArguments],
            environment: variables,
            files: loaded.files.byName,
            hostFiles,
            modules: bound,
            now: readSystemTime,
            random: fillWithRandom,
            stderr: stderr.sink.write,
            stdout: stdout.sink.write,
          },
        });
      } finally {
        stdout.flush();
        stderr.flush();
      }
    };
  };
}

const cancelledRun = () => failedExecutionResult("callerCancellation", "instantiation", "caller.cancelled",
  "Raw execution was cancelled by the caller before guest entry.");
