// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// JSObject's property access and JSHost, as .NET's browser runtime serves them. Each typed getter and setter is its own
// import, whose types convert the value.

export const getProperty = (self, name) => self[name];

export const setProperty = (self, name, value) => {
  self[name] = value;
};

export const hasProperty = (self, name) => name in self;

export const typeOfProperty = (self, name) => typeof self[name];

export const globalObject = () => globalThis;

// A module the host bound for the program's imports, which JSHost.ImportAsync completes with.
export const boundModule = modules => name => Object.hasOwn(modules, name) ? modules[name] : null;
