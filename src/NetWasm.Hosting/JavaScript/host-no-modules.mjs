// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { snapshotNamespaces } from "./page-modules.mjs";

const none = Object.freeze({});

// For a program that calls no JavaScript module, in place of createProgramModules: it binds nothing. What an application
// passes to open() is checked as for any other program.
export function createNoModules() {
  return ({ modules }) => {
    snapshotNamespaces(modules ?? {}, "page module");
    return none;
  };
}
