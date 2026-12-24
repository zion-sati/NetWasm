// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT
// Serves WASI functions with the app's own. C# waits for them, so each must answer with its value, not a promise.

import { isEngineCrash } from "./engine-crash.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

export const servedFailure = (name, cause) => new NetWasmHostError(`${name} failed: ${cause?.message ?? cause}`, { cause });

// `serve` calls the app's function and gives the program its result. `name` is the function's, for messages. C# may stop
// anywhere for one, with its objects half changed: nothing may call it then, and a failure ends the session.
export const serveFunction = (host, name, serve) => (...given) => {
  host.serving = name;
  try {
    const answer = serve(...given);
    host.serving = undefined;
    return answer;
  } catch (cause) {
    const failure = isEngineCrash(cause) ? cause : servedFailure(name, cause);
    host.halt(failure);
    throw failure;
  }
};

// A function of a module given to open() or createHost().
export function suppliedFunction(modules, module, name) {
  const served = Object.hasOwn(modules, module) ? modules[module] : undefined;
  if (typeof served?.[name] !== "function") throw new NetWasmHostError(`modules["${module}"] has no function ${name}`);
  return (...values) => served[name](...values);
}
