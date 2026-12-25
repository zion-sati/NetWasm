// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

export const twice = value => value * 2;

// Settles after the program has returned to the page.
export const later = value => new Promise(resolve => setTimeout(() => resolve(value), 5));

// Runs the program's delegate while the program waits for this call.
export const callBack = callback => callback(20) + 1;
