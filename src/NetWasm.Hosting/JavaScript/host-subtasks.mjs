// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The Component Model's subtasks, in a generated host whose program can wait: calls that return to the program before
// their work is done. A subtask that returned raises an event.

const started = 1;
const returned = 2;
const cancelledBeforeReturned = 4;
const subtaskEvent = 1;

export function createSubtasks(waitables) {
  const end = subtask => {
    if (subtask.state !== started) return;
    subtask.state = cancelledBeforeReturned;
    subtask.stop();
  };

  return Object.freeze({
    // `begin` starts the work and gives the action that stops it. It calls `complete` once the work is done, later, with
    // what writes the result, if there is one: a call the program cancelled has nowhere to put it.
    start(begin) {
      const subtask = { state: started, abandon: () => end(subtask) };
      const handle = waitables.add(subtask);
      subtask.stop = begin((writeResult = () => {}) => {
        if (subtask.state !== started) return;
        writeResult();
        subtask.state = returned;
        waitables.raise(subtask, subtaskEvent, returned);
      });
      return (handle << 4) | started;
    },
    cancel(handle) {
      const subtask = waitables.find(handle);
      end(subtask);
      return subtask.state;
    },
    drop(handle) {
      const subtask = waitables.find(handle);
      if (subtask.state === started) throw new WebAssembly.RuntimeError("a subtask cannot be dropped before it returns");
      waitables.remove(subtask);
    },
  });
}
