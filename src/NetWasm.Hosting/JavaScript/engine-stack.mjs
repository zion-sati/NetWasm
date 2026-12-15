// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The engine's call stack, which Wasm code can neither read nor recover from exhausting: the engine's stack-overflow
// error passes through a Wasm catch_all. JavaScript can catch it, so the host answers for the program. Only a program
// that checks the stack loads this module: it serves stack_headroom_levels once loaded.

import { isStackExhaustion } from "./stack-exhaustion.mjs";

// The room RuntimeHelpers.TryEnsureSufficientExecutionStack promises: NativeAOT's MinExecutionStackSize for 32-bit
// targets, 64 KiB.
export const stackHeadroomBytes = 64 * 1024;
// Checking costs about as much as the stack it tries, so far from the limit an answer also vouches for
// stackLevelGrant further levels of methods that check the stack, if each uses at most stackBytesPerLevel: CoreLib
// counts the levels and asks again only above them. Closer to the limit it vouches for fewer, and with only the
// headroom left, for none.
export const stackLevelGrant = 256;
export const stackBytesPerLevel = 1024;

// Applying a function to an argument list puts the whole list on the stack, or throws the engine's stack-overflow
// error when it doesn't fit. A probe nests applications of 4,096 arguments (32 KiB) each: V8 applies longer lists on
// a slower path, and one list of 40,960 took four times as long as ten nested ones. Every frame applies the same list,
// made on the first check, so that a program that never checks holds none of it.
const argumentsPerFrame = 4096;
const bytesPerFrame = argumentsPerFrame * 8;
const headroomFrames = stackHeadroomBytes / bytesPerFrame;
// The frames each grant tries, largest first: the headroom and room for that many further levels. The last vouches
// for none.
const grantFrames = [stackLevelGrant, 128, 64, 32, 0].map(
  grant => headroomFrames + grant * stackBytesPerLevel / bytesPerFrame);
let frameArguments = null;
// Taken when the module loads, so that script the page runs later can't change what a probe calls.
const apply = Reflect.apply;

// The frames still to nest. They are counted on the way back, so that an optimizing engine keeps every one.
let framesLeft = 0;
function nest(list) {
  return --framesLeft <= 0 ? 1 : apply(nest, undefined, list) + 1;
}

function fits(frames) {
  if (frameArguments === null) warmUp();
  framesLeft = frames;
  try {
    return apply(nest, undefined, frameArguments) === frames;
  } catch (error) {
    if (isStackExhaustion(error)) return false;
    throw error;
  }
}

// SpiderMonkey's interpreter keeps a function's arguments off the native stack, which Wasm code uses: there a probe of
// 64 KiB used about 5 KiB of it, and Firefox's first probe vouched for 256 levels with 100 KiB left. Its compiled
// code puts them on the native stack. So the first check runs the probe enough times, with lists of one argument (the
// list itself), for any engine to compile it, before any probe counts.
function warmUp() {
  const one = [null];
  one[0] = one;
  for (let i = 0; i < probeWarmUpRuns; i++) {
    framesLeft = 2;
    apply(nest, undefined, one);
  }
  frameArguments = new Array(argumentsPerFrame).fill(0);
  frameArguments[0] = frameArguments;
}
const probeWarmUpRuns = 200;

// The grant to try first: the one below the largest that last fitted, so that a program working close to the limit
// tries one larger grant per question, and one that has returned from there gets back to the largest in a few.
let firstGrant = 0;

// How many further levels the engine's stack has room for, or -1 when it lacks the headroom at the caller's depth.
// Any other error is the caller's.
export function stackHeadroomLevels() {
  for (let grant = firstGrant; grant < grantFrames.length; grant++) {
    if (fits(grantFrames[grant])) {
      firstGrant = Math.max(grant - 1, 0);
      return (grantFrames[grant] - headroomFrames) * bytesPerFrame / stackBytesPerLevel;
    }
  }
  firstGrant = grantFrames.length - 1;
  return -1;
}

// RuntimeHelpers.TryEnsureSufficientExecutionStack asks this. The services an optional host module adds are found by a
// registered symbol, not by a module both import: a module they share would be a file of its own that every page loads.
(globalThis[Symbol.for("netwasm.host.optionalServices")] ??= Object.create(null))
  .stack_headroom_levels = stackHeadroomLevels;
