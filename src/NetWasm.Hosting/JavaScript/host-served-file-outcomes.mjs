// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How the app's own files tell C# that something failed.

import { createOutcomes } from "./host-served-outcomes.mjs";
import { errorCodes } from "./host-wasi-file-types.mjs";

export const fileOutcomes = /* @__PURE__ */ createOutcomes("wasi:filesystem/types", value => errorCodes.includes(value?.tag));
