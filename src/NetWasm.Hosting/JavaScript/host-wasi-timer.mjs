// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:clocks' wait-for for a generated host: a subtask that a timer of the host completes.

const nanosecondsPerMillisecond = 1_000_000;
// A longer delay overflows setTimeout's, which then fires at once.
const maximumDelay = 0x7fffffff;

export const waitFor = subtasks => nanoseconds => subtasks.start(complete => {
  let timer;
  const wait = remaining => {
    const delay = Math.min(remaining, maximumDelay);
    timer = setTimeout(() => {
      if (remaining > delay) wait(remaining - delay);
      else complete();
    }, delay);
  };
  // An unsigned value beyond the signed ones arrives as a negative one: a time that has passed.
  wait(nanoseconds <= 0n ? 0 : Math.ceil(Number(nanoseconds) / nanosecondsPerMillisecond));
  return () => clearTimeout(timer);
});
