// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What wasi:http/types accepts as the parts of a request and a response.

export const tokenPattern = /^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$/u;
export const schemePattern = /^[A-Za-z][A-Za-z0-9+.-]*$/u;
export const pathPattern = /^[^\s\u0000-\u001f\u007f]*$/u;
export const authorityPattern = /^[^\s\u0000-\u001f\u007f/?#]+$/u;

// Throws an expected failure: its payload is the interface's error, which is nothing for a plain result.
export const refuse = (message, payload) => { throw Object.assign(new Error(message), { payload }); };
