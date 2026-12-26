// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:cli/stderr, bundled into the generated host: the lines are what the cases see of standard error.
export const writeViaStream = async data => {
  const decoder = new TextDecoder();
  let rest = "";
  for await (const chunk of data) {
    const lines = (rest + decoder.decode(chunk, { stream: true })).split("\n");
    rest = lines.pop();
    globalThis.behaviorState.errors.push(...lines);
  }
  return { tag: "ok" };
};
