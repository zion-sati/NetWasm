// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Mirrors worker notifications: one-way, delivered after the import returns,
// so a handler never runs inside a guest call.
export function createNotifier(handler, isOpen) {
  return function notify(operation, arguments_ = []) {
    if (typeof operation !== "string" || operation.length === 0 || !Array.isArray(arguments_)) {
      throw new TypeError("page notification requires a name and argument array");
    }
    if (handler === undefined || !isOpen()) return;
    const value = Object.freeze({ operation, arguments: Object.freeze([...arguments_]) });
    queueMicrotask(() => {
      try {
        Promise.resolve(handler(value)).catch(reportNotificationError);
      } catch (cause) {
        reportNotificationError(cause);
      }
    });
  };
}

function reportNotificationError(cause) {
  if (typeof globalThis.reportError === "function") globalThis.reportError(cause);
  else console.error(cause);
}
