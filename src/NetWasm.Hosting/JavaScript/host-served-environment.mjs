// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Gives the program the environment that the app's own functions return.

import { getArguments, getEnvironment } from "./host-wasi-environment.mjs";
import { list, string } from "./host-served-checks.mjs";

export const serveEnvironment = (canonical, call) => result => {
  const variables = list(call()).map(variable => {
    const [name, value] = list(variable).map(string);
    return { name, value: string(value) };
  });
  getEnvironment(canonical, variables)(result);
};

export const serveArguments = (canonical, call) => result => getArguments(canonical, list(call()).map(string))(result);

// None is undefined.
export const serveDirectory = (canonical, call) => result => {
  const directory = call();
  const address = canonical.toNumber(result);
  if (directory !== undefined) canonical.writeString(address + canonical.pointerSize, string(directory));
  canonical.view().setUint8(address, directory === undefined ? 0 : 1);
};
