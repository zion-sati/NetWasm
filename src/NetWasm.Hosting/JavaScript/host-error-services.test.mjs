// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { openErrorChannel } from "./host-error-services.mjs";
import { interopHandles } from "./host-interop-handles.mjs";

test("the channel keeps an error in the instance's own handles", () => {
  const host = {}, error = new Error("why");
  openErrorChannel(host);
  host.errors.captureThrow(error);
  assert.equal(interopHandles(host).get(host.errors.services.error_take()), error);
});
