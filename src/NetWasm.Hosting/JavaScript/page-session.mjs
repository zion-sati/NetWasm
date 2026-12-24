// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import {
  consoleLine,
  createLineOutput,
  mergeEnvironment,
  readEnvironmentOverride,
} from "./session-options.mjs";
import { snapshotExportNames } from "./page-export-names.mjs";
import { bindModules, snapshotNamespaces } from "./page-modules.mjs";
import { createNotifier } from "./page-notifier.mjs";
import { readOpenOptions } from "./page-open-options.mjs";
import { createPageSurface } from "./page-surface.mjs";
import { assertExactDataObject, assertPlainDataObject } from "./plain-data-object.mjs";
import { createSessionCollection } from "./session-collection.mjs";
import { createPrefetchedFetch } from "./prefetched-fetch.mjs";

const factoryKeys = [
  "configuration", "manifestUrl", "modules", "platform", "platformProviderCatalog", "snapshotDeploymentManifest",
];
const requestKeys = ["exports", "options", "startup"];
// The generated module passes the responses it started fetching when it loaded.
const prefetchedRequestKeys = ["exports", "options", "prefetched", "startup"];
const wallClockModule = "wasi:clocks/system-clock@0.3.2";
const randomModules = Object.freeze({
  "wasi:random/insecure@0.3.2": ["getInsecureRandomBytes", "getInsecureRandomU64"],
  "wasi:random/random@0.3.2": ["getRandomBytes", "getRandomU64"],
});
const insecureSeedModule = "wasi:random/insecure-seed@0.3.2";

// Hosts one JsModule deployment in the page realm: exports are called directly,
// and import modules run beside the page, so they may use the DOM.
// requestIdle calls back when the host is idle (null where nothing does): whenever the module has run, the
// session lets its collector use the next idle period. quietTimer is the host's timer and clock (null without
// them): once the module has run and then stayed quiet, the session lets its collector collect what the
// program dropped.
export function createPageSessionFactory(createExportSession, requestIdle = null, quietTimer = null) {
  if (typeof createExportSession !== "function") {
    throw new TypeError("page session export-session factory is required");
  }
  if (requestIdle !== null && typeof requestIdle !== "function") {
    throw new TypeError("page session idle scheduler must be a function");
  }
  if (quietTimer !== null && (typeof quietTimer !== "object" || typeof quietTimer.setTimer !== "function"
      || typeof quietTimer.now !== "function")) {
    throw new TypeError("page session quiet timer must be a timer and a clock");
  }
  return function createPageSession(options) {
    assertExactDataObject(options, factoryKeys, "page session options");
    const bundled = snapshotNamespaces(options.modules, "bundled page module");

    return Object.freeze(async function openPage(request) {
      assertPlainDataObject(request, "page session open request");
      assertExactDataObject(request, Object.hasOwn(request, "prefetched") ? prefetchedRequestKeys : requestKeys,
        "page session open request");
      const exportNames = snapshotExportNames(request.exports);
      const openOptions = readOpenOptions(request.options);
      let open = true;
      const notify = createNotifier(openOptions.onNotification, () => open);
      // Set once the session is open: the module ran, so its collector may use the host's next idle period, and
      // the quiet that follows the module's last run.
      let collection = null;
      const moduleRan = () => collection?.();
      const consumerModules = bindModules(
        bundled,
        snapshotNamespaces(openOptions.modules ?? {}, "page module"),
        notify);
      const stdout = createLineOutput(openOptions.stdout ?? consoleLine("log"));
      const stderr = createLineOutput(openOptions.stderr ?? consoleLine("error"));
      const openSession = createExportSession(Object.freeze({
        configuration: mergeEnvironment(options.configuration,
          readEnvironmentOverride(openOptions.environment, "page session environment")),
        consumerModules,
        manifestUrl: options.manifestUrl,
        platform: withPrefetchedResponses(withPlatformHooks(options.platform, openOptions.platform),
          request.prefetched),
        platformProviderCatalog: options.platformProviderCatalog,
        observeImportCall: moduleRan,
        snapshotDeploymentManifest: options.snapshotDeploymentManifest,
        stderr: stderr.sink,
        stdout: stdout.sink,
      }));
      const session = await openSession(Object.freeze({ startup: request.startup }));
      // The session settles failure (never rejects it) on a trap, fatal error or close.
      session.failure.then(() => {
        open = false;
        stdout.flush();
        stderr.flush();
      });
      const actual = Object.keys(session.exports).sort();
      if (actual.length !== exportNames.length
          || actual.some((name, index) => name !== exportNames[index])) {
        const mismatch = new TypeError("page session exports do not match the generated module");
        try {
          await session.close();
        } catch (cause) {
          throw new AggregateError([mismatch, cause], "page session startup failed");
        }
        throw mismatch;
      }
      const surface = createPageSurface({
        close: () => {
          open = false;
          return session.close();
        },
        exportNames, moduleRan, session,
      });
      collection = createSessionCollection({
        collectWhenIdle: session.collectWhenIdle,
        collectWhenQuiet: session.collectWhenQuiet,
        ended: session.failure,
        quietTimer,
        requestIdle,
      });
      moduleRan();
      return surface;
    });
  };
}

// Requests for the files the generated module prefetched take its responses.
function withPrefetchedResponses(platform, responses) {
  if (responses === undefined) return platform;
  return Object.freeze({ ...platform, fetch: createPrefetchedFetch({ fetch: platform.fetch, responses }) });
}

// Test hooks replace the system clock and the random sources the WASI platform supplies.
function withPlatformHooks(platform, hooks) {
  if (hooks === undefined) return platform;
  return Object.freeze({
    ...platform,
    createImports(request) {
      const importSet = platform.createImports(request);
      return Object.freeze({
        imports: applyPlatformHooks(importSet.imports, hooks),
        release: importSet.release,
      });
    },
  });
}

function applyPlatformHooks(imports, hooks) {
  const result = { ...imports };
  if (hooks.now !== undefined && result[wallClockModule] !== undefined) {
    result[wallClockModule] = Object.freeze({ ...result[wallClockModule], now: () => readDatetime(hooks.now()) });
  }
  if (hooks.random !== undefined) {
    const bytes = length => {
      const value = new Uint8Array(Number(length));
      hooks.random(value);
      return value;
    };
    const u64 = () => new DataView(bytes(8).buffer).getBigUint64(0, true);
    for (const [module, [bytesName, u64Name]] of Object.entries(randomModules)) {
      if (result[module] !== undefined) {
        result[module] = Object.freeze({ ...result[module], [bytesName]: bytes, [u64Name]: u64 });
      }
    }
    if (result[insecureSeedModule] !== undefined) {
      result[insecureSeedModule] = Object.freeze({ ...result[insecureSeedModule], getInsecureSeed: () => [u64(), u64()] });
    }
  }
  return result;
}

function readDatetime(milliseconds) {
  if (typeof milliseconds !== "number" || !Number.isFinite(milliseconds) || milliseconds < 0) {
    throw new TypeError("page session now() must return non-negative epoch milliseconds");
  }
  const seconds = Math.floor(milliseconds / 1000);
  return { seconds: BigInt(seconds), nanoseconds: Math.round((milliseconds - seconds * 1000) * 1e6) };
}
