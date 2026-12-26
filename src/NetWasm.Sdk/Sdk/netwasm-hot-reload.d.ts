// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

/** What a look at the newest build came to. */
type NetWasmHotReloadResult =
  /** The page runs the newest build. A reason says why the page could not tell, or why it did not load again. */
  | { outcome: "current"; reason?: string }
  /** The programs took the edit and kept their state. */
  | { outcome: "applied" }
  /** The page loads again, unless a listener of `netwasm-reload` prevented it. */
  | { outcome: "reload"; reason: string };

/**
 * Hot reload, in a page of a Debug build that was asked for it. The page looks at each build that the development server
 * announces, so an app needs this only when its server cannot announce one.
 */
declare var netwasmHotReload: { update(): Promise<NetWasmHotReloadResult> } | undefined;

interface WindowEventMap {
  /** Before the page loads again for an edit. `preventDefault()` leaves loading it to the listener. */
  "netwasm-reload": CustomEvent<{ reason: string }>;
}

declare module "*/netwasm.hot-reload.mjs" {
  export function update(): Promise<NetWasmHotReloadResult>;
}
