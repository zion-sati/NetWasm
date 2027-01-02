// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// What a hot-reload build's host needs of the site that serves it. The development server's script raises an event before it
// applies an edit, and answers one that asks whether it can; each waits for the promises added to it.

export const browserEdits = Object.freeze({
  listFiles: async baseUrl => (await fetch(new URL("./startup.json", baseUrl), { cache: "no-store" })).json(),
  onEdit: prepare => globalThis.addEventListener("netwasm-hot-reload-hosts", edit => edit.pending.push(prepare())),
  takesLoadPatch: async name => {
    const start = Object.assign(new Event("netwasm-hot-reload-start"), { program: name, pending: [] });
    globalThis.dispatchEvent(start);
    return (await Promise.all(start.pending)).includes(true);
  },
});
