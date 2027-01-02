// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import test from "node:test";
import { fileURLToPath } from "node:url";
import { runInNewContext } from "node:vm";

const file = fileURLToPath(new URL("./netwasm-reload.js", import.meta.url));

// The script in a page, which is shown or hidden.
function open(visibilityState) {
  const page = { reloads: 0, streams: [] };
  const document = new EventTarget();
  Object.assign(document, { visibilityState, currentScript: { src: "http://localhost:5080/_netwasm/reload.js?version=3" } });
  class EventSource extends EventTarget {
    constructor(address) {
      super();
      page.streams.push(Object.assign(this, { address, open: true }));
    }
    close() { this.open = false; }
  }
  page.show = state => {
    document.visibilityState = state;
    document.dispatchEvent(new Event("visibilitychange"));
  };
  page.listening = () => page.streams.filter(stream => stream.open).length;
  runInNewContext(readFileSync(file, "utf8"), { document, EventSource, URL, location: { reload: () => page.reloads++ } }, { filename: file });
  return page;
}

test("a page loads again when the server says so", () => {
  const page = open("visible");
  assert.equal(page.streams[0].address, "/_netwasm/events?version=3");
  assert.equal(page.reloads, 0);
  page.streams[0].dispatchEvent(new Event("reload"));
  assert.equal(page.reloads, 1);
});

test("a page listens only while it is shown", () => {
  const page = open("hidden");
  assert.equal(page.streams.length, 0);
  page.show("visible");
  assert.equal(page.listening(), 1);
  page.show("hidden");
  assert.equal(page.listening(), 0);
  page.show("visible");
  assert.deepEqual([page.streams.length, page.listening()], [2, 1]);
});
