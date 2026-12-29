// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { bindModules, snapshotNamespaces } from "./page-modules.mjs";
import { createNotifier } from "./page-notifier.mjs";

// The JavaScript modules of a program that calls them. `bundled` are the build's, and `notify` sends the notifications of
// a host that has its own way to. The function it returns binds them for one run, with those the application passed to
// open(), whose onNotification gets the notifications while `isOpen` says so.
export function createProgramModules(bundled, notify) {
  const own = snapshotNamespaces(bundled, "bundled page module");
  return ({ modules, onNotification }, isOpen) => bindModules(own, snapshotNamespaces(modules ?? {}, "page module"),
    notify ?? createNotifier(onNotification, isOpen));
}
