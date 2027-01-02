// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How functions of the app's tell C# that something failed: with an error-code of their interface.

import { outcome } from "./host-served-checks.mjs";

export const createOutcomes = (interfaceName, isErrorCode) => Object.freeze({
  // What a function threw, as an outcome. Without a payload it is a mistake in the function, not a failure it reports.
  thrown(cause) {
    if (!isErrorCode(cause?.payload)) throw cause;
    return { tag: "err", val: cause.payload };
  },
  check(value) {
    const { tag, val } = outcome(value);
    if (tag === "err" && !isErrorCode(val)) {
      throw new TypeError(`${JSON.stringify(val)} is not { tag } with an error-code of ${interfaceName}`);
    }
    return value;
  },
});
