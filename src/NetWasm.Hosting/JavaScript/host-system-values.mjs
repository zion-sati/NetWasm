// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The time and the random numbers of a program whose app serves neither itself.

// Milliseconds since 1970.
export const readSystemTime = () => performance.timeOrigin + performance.now();

// Fills an integer array and returns it.
export const fillWithRandom = values => crypto.getRandomValues(values);
