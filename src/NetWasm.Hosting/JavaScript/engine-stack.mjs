// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The engine's call stack, which Wasm code can neither read nor recover from exhausting: the engine's stack-overflow
// error passes through a Wasm catch_all. JavaScript can catch it, so the host answers for the program.

// The room RuntimeHelpers.TryEnsureSufficientExecutionStack promises: NativeAOT's MinExecutionStackSize for 32-bit
// targets, 64 KiB.
export const stackHeadroomBytes = 64 * 1024;
// Checking costs about as much as the stack it tries, so far from the limit one check also vouches for the next
// stackCheckGrant checks, if each uses at most stackBytesPerCheck before the next: a recursion that checks at every
// level asks the host once in that many levels. Closer to the limit it vouches for fewer, and with only the headroom
// left, for none.
export const stackCheckGrant = 256;
export const stackBytesPerCheck = 1024;

// Applying a function to an argument list puts the whole list on the stack, or throws the engine's stack-overflow
// error when it doesn't fit. A probe nests applications of 4,096 arguments (32 KiB) each: V8 applies longer lists on
// a slower path, and one list of 40,960 took four times as long as ten nested ones. Every frame applies the same list,
// made on the first check, so that a program that never checks holds none of it.
const argumentsPerFrame = 4096;
const bytesPerFrame = argumentsPerFrame * 8;
const headroomFrames = stackHeadroomBytes / bytesPerFrame;
// The frames each grant tries, largest first: the headroom and room for that many further checks. The last vouches
// for none.
const grantFrames = [stackCheckGrant, 128, 64, 32, 0].map(
  grant => headroomFrames + grant * stackBytesPerCheck / bytesPerFrame);
let frameArguments = null;

// The frames still to nest. They are counted on the way back, so that an optimizing engine keeps every one.
let framesLeft = 0;
function nest(list) {
  return --framesLeft <= 0 ? 1 : Reflect.apply(nest, undefined, list) + 1;
}

function fits(frames) {
  if (frameArguments === null) warmUp();
  framesLeft = frames;
  try {
    return Reflect.apply(nest, undefined, frameArguments) === frames;
  } catch (error) {
    if (isStackExhaustion(error)) return false;
    throw error;
  }
}

// SpiderMonkey's interpreter keeps a function's arguments off the native stack, which Wasm code uses: there a probe of
// 64 KiB used about 5 KiB of it, and Firefox's first probe vouched for 256 checks with 100 KiB left. Its compiled
// code puts them on the native stack. So the first check runs the probe enough times, with lists of one argument (the
// list itself), for any engine to compile it, before any probe counts.
function warmUp() {
  const one = [null];
  one[0] = one;
  for (let i = 0; i < probeWarmUpRuns; i++) {
    framesLeft = 2;
    Reflect.apply(nest, undefined, one);
  }
  frameArguments = new Array(argumentsPerFrame).fill(0);
  frameArguments[0] = frameArguments;
}
const probeWarmUpRuns = 200;

// The grant to try first: the one below the largest that last fitted, so that a program working close to the limit
// tries one larger grant per question, and one that has returned from there gets back to the largest in a few.
let firstGrant = 0;

// How many further checks may pass without asking, or -1 when the engine's stack lacks the headroom at the caller's
// depth. Any other error is the caller's.
export function stackHeadroomChecks() {
  for (let grant = firstGrant; grant < grantFrames.length; grant++) {
    if (fits(grantFrames[grant])) {
      firstGrant = Math.max(grant - 1, 0);
      return (grantFrames[grant] - headroomFrames) * bytesPerFrame / stackBytesPerCheck;
    }
  }
  firstGrant = grantFrames.length - 1;
  return -1;
}

// The error an engine throws when its call stack runs out: V8's and JavaScriptCore's RangeError "Maximum call stack
// size exceeded", SpiderMonkey's InternalError "too much recursion". A wrapper's cause counts.
export function isStackExhaustion(error) {
  for (let current = error, depth = 0; current !== null && typeof current === "object" && depth < 8; depth++) {
    if (isEngineStackError(current)) return true;
    current = Object.hasOwn(current, "cause") ? current.cause : null;
  }
  return false;
}

function isEngineStackError(error) {
  let name;
  let message;
  try {
    name = error.name;
    message = error.message;
  } catch {
    return false;
  }
  if (typeof message !== "string") return false;
  return (name === "RangeError" && message.startsWith("Maximum call stack size exceeded"))
    || (name === "InternalError" && message === "too much recursion");
}
