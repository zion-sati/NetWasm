// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import * as page from "./browser/HostBehavior.mjs";
import * as host from "./browser/HostBehavior.host.mjs";
import { createOpener } from "./load.mjs";

const read = async name => new Uint8Array(await (await fetch(new URL(`./browser/${name}`, import.meta.url))).arrayBuffer());

export const openers = {
  page: { files: page, open: page.open },
  custom: { files: host, open: createOpener(host, "HostBehavior.wasm", read) },
};
