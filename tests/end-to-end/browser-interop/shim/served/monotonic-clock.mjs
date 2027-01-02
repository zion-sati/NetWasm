// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { monotonicClock } from "@bytecodealliance/preview3-shim/clocks";

export const { now, getResolution, waitFor } = monotonicClock;
