// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The entry of a generated host in a browser's Web Worker.

import { selectIdleScheduler, selectQuietTimer } from "./host-idle-scheduler.mjs";
import { createHostPageFactory } from "./host-page.mjs";
import { createHostWorker } from "./host-worker.mjs";
import { createPostingNotifier } from "./host-worker-notifier.mjs";
import { webPlatform } from "./browser-web-platform.mjs";
import { bindModules, snapshotNamespaces } from "./page-modules.mjs";

const createHostPage = createHostPageFactory({
  compile: webPlatform.compileCoreModule,
  digest: webPlatform.digest,
  fetch: webPlatform.fetch,
  quietTimer: selectQuietTimer(globalThis),
  requestIdle: selectIdleScheduler(globalThis),
});

// `app` is createHostPage's, and `fileMounts` those of a program that uses files.
export function startHostWorker({ fileMounts, modules, ...app }) {
  const notify = createPostingNotifier(message => globalThis.postMessage(message));
  const host = createHostWorker({
    files: fileMounts,
    // The modules are bound here, so that one that fails to give its functions is a failed start.
    openPage: request => createHostPage({
      ...app,
      hostFiles: fileMounts?.hostFiles,
      modules: bindModules(snapshotNamespaces(modules, "bundled worker module"), [], notify),
    })(request),
    post: (message, moved) => globalThis.postMessage(message, moved),
  });
  globalThis.addEventListener("message", event => host.receive(event.data));
  globalThis.addEventListener("messageerror", () => host.fail(new Error("The worker could not read a message of its page"), "message"));
}
