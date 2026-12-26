// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// node start.mjs <HostSize.node.mjs> <empty|one|interop|everything|nothing> <load|call>: loads the app and, with `call`,
// starts it and makes its first call. measure.py counts the instructions.
import { pathToFileURL } from "node:url";

const [entry, app, step] = process.argv.slice(2);
if (app !== "nothing") {
  const { open } = await import(pathToFileURL(entry).href);
  if (step === "call") {
    const session = await open();
    const argument = { empty: 1, one: 1, everything: "", interop: new Request("http://size.test/path?key=k") }[app];
    const result = await session.run(argument);
    if (app === "interop" && await result.text() !== "/path6") throw new Error("The interop app answered differently.");
  }
}
process.exit(0);
