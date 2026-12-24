// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import * as page from "./browser/HostBehavior.mjs";

export const openers = { page: { files: page, open: page.open } };
