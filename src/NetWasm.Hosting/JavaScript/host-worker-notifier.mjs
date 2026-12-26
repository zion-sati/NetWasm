// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Sends a worker's notifications to its page. Posting one never runs the page's handler inside the program's call, so it is
// done at once: a value that cannot be sent is the error of the function that notified.
export function createPostingNotifier(post) {
  return function notify(operation, values = []) {
    if (typeof operation !== "string" || operation.length === 0 || !Array.isArray(values)) {
      throw new TypeError("worker notification requires a name and argument array");
    }
    post({ kind: "notification", operation, arguments: values });
  };
}
