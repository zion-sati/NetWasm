// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { createHash, webcrypto } from "node:crypto";
import test from "node:test";
import { createBrowserRawExportSession } from "./browser-raw-export-session.mjs";
import { validateDeploymentManifest } from "./deployment-manifest-validator.mjs";
import { platformProviderCatalog } from "./platform-provider-catalog.generated.mjs";
import { createWasiFilesystem } from "./wasi-filesystem.mjs";
import { createBrowserSidecarMaterializer } from "./browser-sidecar-materializer.mjs";
import { timeZoneContainer } from "./timezone-container-fixture.test.mjs";

const encoder = new TextEncoder();
const decoder = new TextDecoder();
const buildFingerprint = "1".repeat(64);
const manifestUrl = "https://example.test/workers/deployment.json";
const application = Buffer.from(
  "AGFzbQEAAAABHQVgBH9/f38Bf2AAAGACf38Bf2AAAX9gA39/fwF/AwcGAAECAwMEBQMBAAEGBgF/AUEACwd5Bw1jbTMycDJfbWVtb3J5AgAOY20zMnAyX3JlYWxsb2MAABFjbTMycDJfaW5pdGlhbGl6ZQABA2FkZAACC2luaXRpYWxpemVkAAMSbmV0d2FzbS5ldmVudHMucnVuAAQXbmV0d2FzbS5ldmVudHMuY2FsbGJhY2sABQokBgQAQQALBgBBASQACwcAIAAgAWoLBAAjAAsEAEEACwQAQQALABUEbmFtZQcOAQALaW5pdGlhbGl6ZWQ=",
  "base64");
// The fixture application with one import from the host_ui import module.
const hostUiApplication = Buffer.from(
  "AGFzbQEAAAABIgZgAX8BfmAEf39/fwF/YAAAYAJ/fwF/YAABf2ADf39/AX8CFwEHaG9zdF91aQtjcmVhdGVfbm9kZQAAAwcGAQIDBAQFBQMBAAEGBgF/AUEACwd5Bw1jbTMycDJfbWVtb3J5AgAOY20zMnAyX3JlYWxsb2MAARFjbTMycDJfaW5pdGlhbGl6ZQACA2FkZAADC2luaXRpYWxpemVkAAQSbmV0d2FzbS5ldmVudHMucnVuAAUXbmV0d2FzbS5ldmVudHMuY2FsbGJhY2sABgokBgQAQQALBgBBASQACwcAIAAgAWoLBAAjAAsEAEEACwQAQQAL",
  "base64");
const reportingApplication = Buffer.from(
  "AGFzbQEAAAABHQVgA39/fwBgBH9/f38Bf2AAAGAAAX9gA39/fwF/AjABD25ldHdhc20uaG9zdC52MRxyZXBvcnRfdGVybWluYWxfZXhjZXB0aW9uX3YxAAADBgUBAgIDBAUDAQABBgYBfwFBAAsHbgYNY20zMnAyX21lbW9yeQIADmNtMzJwMl9yZWFsbG9jAAERY20zMnAyX2luaXRpYWxpemUAAgZyZXBvcnQAAxJuZXR3YXNtLmV2ZW50cy5ydW4ABBduZXR3YXNtLmV2ZW50cy5jYWxsYmFjawAFCiIFBABBAAsGAEEBJAALCgBBB0EAQQAQAAsEAEEACwQAQQAL",
  "base64");
const rawAdapter = encoder.encode(`
export const rawAdapterMetadata = Object.freeze({
  abiVersion: 2,
  bindingIdentities: Object.freeze([]),
  requiredCapabilities: Object.freeze([]),
  target: "wasm32",
  witSourceFingerprint: "sha256:${"2".repeat(64)}",
});
export function createAdapter(request) {
  return Object.freeze({
    imports: Object.freeze(Object.create(null)),
    metadata: request.metadata,
  });
}
`);
const runtimeLayout = encoder.encode(JSON.stringify({
  schemaVersion: 3,
  runtimeFeatures: [],
  nativeImports: [],
  importModules: [],
  target: "wasm32",
  applicationStaticDataEnd: 0,
  managedExecutableEntryPoint: null,
}));

function interop(imports = [], exports = [
  { name: "add", parameters: ["i32", "i32"], result: "i32" },
  { name: "initialized", parameters: [], result: "i32" },
], importModules = []) {
  return encoder.encode(JSON.stringify({
    version: 2,
    target: "wasm32",
    statusAbi: { successStatus: 0, hostFailureStatus: 1, scalarResultOffset: 0 },
    targetLayout: {
      managedReferenceSize: 4,
      stringLengthOffset: 4,
      stringDataOffset: 8,
      arrayLengthOffset: 4,
      arrayDataPointerOffset: 8,
      spanReferenceOffset: 0,
      spanLengthOffset: 4,
    },
    imports,
    exports,
    callbacks: [],
    witImports: [],
    importModules,
  }));
}

function sha256(bytes) {
  return createHash("sha256").update(bytes).digest("hex");
}

function artifact(relativePath, role, mediaType, bytes, schemaVersion = null) {
  return { relativePath, role, mediaType, sha256: sha256(bytes), schemaVersion };
}

function fixture({
  applicationBytes = application,
  applicationImports = [],
  configuration = {},
  consumerModules = Object.freeze(Object.create(null)),
  executionContract = "netwasm:browser/jsexport@1.0.0",
  filesystemDisposeError = null,
  interopImports = [],
  interopExports = undefined,
  interopImportModules = [],
  manifestTarget = "wasm32",
  mutateOptions = null,
  requiredImportModules = [],
  requiredImports = [],
  timeZoneBytes = null,
  typeSymbolsBytes = null,
} = {}) {
  const interopManifest = interop(interopImports, interopExports, interopImportModules);
  const artifacts = [
    artifact("worker.wasm", "application", "application/wasm", applicationBytes),
    artifact("worker.raw-adapter.mjs", "raw-adapter", "text/javascript", rawAdapter),
    artifact("runtime-layout.json", "runtime-layout", "application/json", runtimeLayout, 1),
    artifact("interop.json", "interop-manifest", "application/json", interopManifest, 1),
  ];
  if (timeZoneBytes !== null) {
    artifacts.push(artifact(
      "worker.wasm.tz-info", "timezone-data", "application/octet-stream", timeZoneBytes, 1));
  }
  if (typeSymbolsBytes !== null) {
    artifacts.push(artifact("worker.wasm.type-symbols", "type-symbols",
      "application/vnd.netwasm.type-symbols;version=1", typeSymbolsBytes, 1));
  }
  const manifest = {
    schemaVersion: 1,
    semanticBuildId: "3".repeat(64),
    deploymentKind: "raw",
    profile: "netwasm0.1",
    target: manifestTarget,
    featureSet: "default",
    executionContract,
    versions: {
      compiler: "1", hosting: "1", runtime: "1", runtimeAbi: "1", sdk: "1", toolchain: "1",
    },
    buildFingerprint,
    runtimeFeatures: timeZoneBytes === null ? [] : ["local-time"],
    artifacts,
    requiredImportModules,
    requiredImports,
    exports: [],
  };
  const manifestBytes = encoder.encode(JSON.stringify(manifest));
  const manifestSha256 = sha256(manifestBytes);
  const files = new Map([
    [manifestUrl, manifestBytes],
    ...artifacts.map(value => [new URL(value.relativePath, manifestUrl).href,
      value.relativePath === "worker.wasm" ? applicationBytes
        : value.relativePath === "worker.raw-adapter.mjs" ? rawAdapter
          : value.relativePath === "runtime-layout.json" ? runtimeLayout
            : value.relativePath === "interop.json" ? interopManifest
              : value.relativePath === "worker.wasm.type-symbols" ? typeSymbolsBytes : timeZoneBytes]),
  ]);
  const modules = new Map();
  let moduleId = 0;
  let filesystemDisposals = 0;
  let shimCalls = 0;
  const outputMessages = [];
  class Descriptor {
    openAt() { return new Descriptor(); }
    read() { return [new Uint8Array(), true]; }
  }
  const output = Object.freeze({ write(bytes) { outputMessages.push(decoder.decode(bytes)); } });
  const options = {
    configuration: {
      applicationImports,
      arguments: [],
      environment: [],
      grants: {
        clocks: [], environment: [], network: "denyAll", preopens: [], randomness: false, temporaryDirectory: false, workingDirectory: false,
      },
      ...configuration,
    },
    consumerModules,
    manifestUrl,
    platform: {
      compileCoreModule: WebAssembly.compile.bind(WebAssembly),
      createFilesystemScope(preopens) {
        const filesystem = createWasiFilesystem(Object.freeze({ hostFiles: null, preopens }));
        return {
          ...filesystem,
          async dispose() {
            filesystemDisposals++;
            await filesystem.dispose();
            if (filesystemDisposeError !== null) throw filesystemDisposeError;
          },
        };
      },
      createModuleUrl(bytes) {
        const url = `blob:netwasm-worker/${++moduleId}`;
        modules.set(url, new Uint8Array(bytes));
        return url;
      },
      createImports() { shimCalls++; throw new Error("imports should not be needed"); },
      createSidecarMaterializer: createBrowserSidecarMaterializer,
      digest: webcrypto.subtle.digest.bind(webcrypto.subtle),
      async fetch(url) {
        const bytes = files.get(url);
        return {
          ok: bytes !== undefined,
          async arrayBuffer() {
            return bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.byteLength);
          },
        };
      },
      async importModule(url) {
        const source = Buffer.from(modules.get(url)).toString("base64");
        return import(`data:text/javascript;base64,${source}#${encodeURIComponent(url)}`);
      },
      revokeModuleUrl(url) { modules.delete(url); },
    },
    platformProviderCatalog,
    snapshotDeploymentManifest: validateDeploymentManifest,
    stderr: output,
    stdout: output,
  };
  mutateOptions?.(options);
  const open = createBrowserRawExportSession(options);
  return {
    filesystemDisposals: () => filesystemDisposals,
    manifestSha256,
    open,
    outputMessages,
    shimCalls: () => shimCalls,
  };
}

test("opens a verified persistent browser library session", async () => {
  const state = fixture();
  const session = await state.open({ startup: { buildFingerprint, manifestSha256: state.manifestSha256 } });
  assert.equal(session.exports.initialized(), 1);
  assert.equal(session.exports.add(20, 22), 42);
  assert.equal(session.exports.add(1, 2), 3);
  assert.equal(state.shimCalls(), 0);
  await session.close();
  assert.equal(await session.failure, null);
  assert.equal(state.filesystemDisposals(), 1);
  assert.throws(() => session.exports.add(1, 1), /closed/);
});

test("pins deployment identity and the library hosting contract", async () => {
  const state = fixture();
  await assert.rejects(() => state.open({ startup: {
    buildFingerprint: "4".repeat(64), manifestSha256: state.manifestSha256,
  } }), /identity/);
  await assert.rejects(() => state.open({ startup: {
    buildFingerprint, manifestSha256: "5".repeat(64),
  } }), /integrity/);

  for (const executionContract of ["wasi-command@0.3.2", "netwasm:worker/jsexport@1.0.0"]) {
    const rejected = fixture({ executionContract });
    await assert.rejects(() => rejected.open({ startup: {
      buildFingerprint, manifestSha256: rejected.manifestSha256,
    } }), /identity/);
  }

  const wrongTarget = fixture({ manifestTarget: "wasm64" });
  await assert.rejects(() => wrongTarget.open({ startup: {
    buildFingerprint, manifestSha256: wrongTarget.manifestSha256,
  } }), /target/);
});

test("routes managed exception diagnostics to the worker stderr sink", async () => {
  const state = fixture({
    applicationBytes: reportingApplication,
    interopExports: [{ name: "report", parameters: [], result: "void" }],
  });
  const session = await state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } });
  session.exports.report();
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(state.outputMessages[0], "Managed exception #7: <no stored message>\n");
  assert.match(state.outputMessages[1], /Managed exception #7 type: type#7/);
  await session.close();
});

test("retains timezone resources until the persistent session closes", async () => {
  const state = fixture({
    configuration: {
      environment: [{ name: "TZ", value: "Australia/Melbourne" }],
      grants: {
        clocks: [], environment: ["TZ"], network: "denyAll", preopens: [], randomness: false, temporaryDirectory: false, workingDirectory: false,
      },
    },
    timeZoneBytes: timeZoneContainer([["Australia/Melbourne", 1]]),
  });
  const session = await state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } });
  assert.equal(state.filesystemDisposals(), 0);
  await session.close();
  assert.equal(state.filesystemDisposals(), 1);
});

test("keeps ordinary JS imports separate from WIT providers", async () => {
  const imported = { call: "status",
    module: "consumer.worker",
    name: "increment",
    parameters: ["i32"],
    result: "i32",
    asyncReturn: null,
    resolveExport: null,
    rejectExport: null,
    cancelExport: null,
  };
  const missing = fixture({ interopImports: [imported] });
  await assert.rejects(() => missing.open({ startup: {
    buildFingerprint, manifestSha256: missing.manifestSha256,
  } }), /import modules do not match the program's imports: missing 'consumer\.worker' \(bundle it/);

  // A module the program does not import is named too, beside a missing one.
  const unexpected = fixture({
    consumerModules: { "extra.module": { run: () => {} } },
    interopImports: [imported],
  });
  await assert.rejects(() => unexpected.open({ startup: {
    buildFingerprint, manifestSha256: unexpected.manifestSha256,
  } }), /missing 'consumer\.worker' .*; not imported by the program 'extra\.module'$/);

  const supplied = fixture({
    consumerModules: { "consumer.worker": { increment: value => value + 1 } },
    interopImports: [imported],
  });
  const session = await supplied.open({ startup: {
    buildFingerprint, manifestSha256: supplied.manifestSha256,
  } });
  assert.equal(session.exports.add(20, 22), 42);
  await session.close();

  assert.throws(() => fixture({ consumerModules: { "wasi:cli/run@0.2.11": {} } }), /reserved/);
  assert.throws(() => fixture({ consumerModules: { "netwasm.host.v1": {} } }), /reserved/);
  assert.throws(() => fixture({ consumerModules: { "consumer.worker": { "": () => {} } } }),
    /invalid/);
  // A constant member stays, for the module JSHost.ImportAsync hands the program.
  assert.doesNotThrow(() => fixture({ consumerModules: { "consumer.worker": { increment: () => 1, version: 1, Format: null } } }));
  // An object member is what a dotted import such as "Format.wrap" reaches into.
  const dotted = fixture({
    consumerModules: { "consumer.worker": { increment: value => value + 1, Format: Object.freeze({ wrap: value => value }) } },
    interopImports: [imported],
  });
  const dottedSession = await dotted.open({ startup: {
    buildFingerprint, manifestSha256: dotted.manifestSha256,
  } });
  assert.equal(dottedSession.exports.add(20, 22), 42);
  await dottedSession.close();
});

// A host may ask to be told of each import the program calls (a page's idle collection does); the observer is
// optional, must be a function, and is no license for other keys.
test("accepts an optional import observer and rejects one that is not a function", async () => {
  let observed = 0;
  const state = fixture({ mutateOptions(options) { options.observeImportCall = () => { observed++; }; } });
  const session = await state.open({ startup: { buildFingerprint, manifestSha256: state.manifestSha256 } });
  assert.equal(session.exports.add(20, 22), 42);
  assert.equal(observed, 0);
  await session.close();
  assert.throws(() => fixture({ mutateOptions(options) { options.observeImportCall = 1; } }),
    /import observer must be a function/);
  assert.throws(() => fixture({ mutateOptions(options) { options.unexpected = () => {}; } }), /shape is invalid/);
});

// The final module imports an import module's functions as they are, so a
// session requires the module like a JSImport module.
test("requires the import modules the final module calls", async () => {
  const missing = fixture({ applicationBytes: hostUiApplication, interopImportModules: ["host_ui"] });
  await assert.rejects(() => missing.open({ startup: {
    buildFingerprint, manifestSha256: missing.manifestSha256,
  } }), /missing 'host_ui'/);

  const supplied = fixture({
    applicationBytes: hostUiApplication,
    consumerModules: { host_ui: { create_node: type => BigInt(type) } },
    interopImportModules: ["host_ui"],
  });
  const session = await supplied.open({ startup: {
    buildFingerprint, manifestSha256: supplied.manifestSha256,
  } });
  assert.equal(session.exports.add(20, 22), 42);
  await session.close();

  // Issue #128: a declared module the final module does not import, such as
  // one for a feature trimming removed, is not required.
  const unused = fixture({ interopImportModules: ["host_ui"] });
  const trimmed = await unused.open({ startup: {
    buildFingerprint, manifestSha256: unused.manifestSha256,
  } });
  assert.equal(trimmed.exports.add(1, 2), 3);
  await trimmed.close();
});

test("releases acquired scopes when provider preparation fails", async () => {
  const wallClock = "wasi:clocks/system-clock@0.3.2";
  const state = fixture({
    requiredImportModules: [wallClock],
    requiredImports: [{
      interface: wallClock,
      name: "now",
      parameters: [],
      results: [`${wallClock}#instant`],
    }],
  });
  await assert.rejects(() => state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } }));
  assert.equal(state.filesystemDisposals(), 1);
});

test("reports startup and cleanup failures together", async () => {
  const wallClock = "wasi:clocks/system-clock@0.3.2";
  const state = fixture({
    filesystemDisposeError: new Error("filesystem cleanup failed"),
    requiredImportModules: [wallClock],
    requiredImports: [{
      interface: wallClock,
      name: "now",
      parameters: [],
      results: [`${wallClock}#instant`],
    }],
  });
  await assert.rejects(() => state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } }), error => {
    assert.equal(error instanceof AggregateError, true);
    assert.match(error.message, /startup failed/);
    assert.equal(error.errors.length, 2);
    return true;
  });
  assert.equal(state.filesystemDisposals(), 1);
});

test("does not release transferred scopes twice when session opening fails", async () => {
  const state = fixture({
    interopExports: [{ name: "missing", parameters: [], result: "void" }],
  });
  await assert.rejects(() => state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } }), /required/);
  assert.equal(state.filesystemDisposals(), 1);
});

// The sidecar materializer mounts sidecars in the filesystem scope, so the generated entry passes both or neither.
test("requires a sidecar materializer exactly with a filesystem scope", () => {
  for (const missing of ["createFilesystemScope", "createSidecarMaterializer"]) {
    assert.throws(() => fixture({ mutateOptions(options) { options.platform[missing] = null; } }),
      /needs a sidecar materializer exactly with a filesystem scope/);
  }
});

// Issue #121: an application that links no filesystem interface gets no
// filesystem scope, so its page bundle carries no filesystem code.
test("opens without a filesystem scope when the application links no filesystem", async () => {
  const state = fixture({ mutateOptions(options) { options.platform.createFilesystemScope = null; options.platform.createSidecarMaterializer = null; } });
  const session = await state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } });
  await session.close();
  assert.equal(state.filesystemDisposals(), 0);
});

// Its local time is then UTC and it finds no zone but UTC's, as desktop .NET without time zone data.
test("time zone data without a filesystem scope is not mounted", async () => {
  const state = fixture({
    configuration: {
      environment: [{ name: "TZ", value: "Australia/Melbourne" }],
      grants: {
        clocks: [], environment: ["TZ"], network: "denyAll", preopens: [], randomness: false, temporaryDirectory: false, workingDirectory: false,
      },
    },
    mutateOptions(options) { options.platform.createFilesystemScope = null; options.platform.createSidecarMaterializer = null; },
    timeZoneBytes: timeZoneContainer([["Australia/Melbourne", 1]]),
  });
  const session = await state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } });
  await session.close();
  assert.equal(state.filesystemDisposals(), 0);
});

// Every Release build writes the exception types' names beside the program; one that links no
// filesystem interface cannot read them and runs with type IDs, as without the file.
test("a program without a filesystem scope opens without mounting its symbols", async () => {
  const state = fixture({
    mutateOptions(options) { options.platform.createFilesystemScope = null; options.platform.createSidecarMaterializer = null; },
    typeSymbolsBytes: encoder.encode("symbols"),
  });
  const session = await state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } });
  await session.close();
});

// Issue 390: the loader keeps the type names for crash reports and the mount hands the file to the program; both
// read it through the open's shared reads, so the page requests it once.
test("an open requests its type-symbols file once for the loader and the mount", async () => {
  const requests = new Map();
  const state = fixture({
    mutateOptions(options) {
      const fetch = options.platform.fetch;
      options.platform.fetch = url => {
        requests.set(url, (requests.get(url) ?? 0) + 1);
        return fetch(url);
      };
    },
    typeSymbolsBytes: encoder.encode("symbols"),
  });
  const session = await state.open({ startup: { buildFingerprint, manifestSha256: state.manifestSha256 } });
  assert.equal(session.exports.add(20, 22), 42);
  await session.close();
  assert.equal(requests.get(new URL("worker.wasm.type-symbols", manifestUrl).href), 1);
  assert.deepEqual([...requests.values()].filter(count => count !== 1), []);
});

test("rejects browser host filesystem paths", () => {
  const state = fixture({ configuration: {
    grants: {
      clocks: [], environment: [], network: "denyAll", randomness: false, temporaryDirectory: false, workingDirectory: false,
      preopens: [{ access: "readOnly", guestPath: "/data", hostPath: "/host/data" }],
    },
  } });
  return assert.rejects(() => state.open({ startup: {
    buildFingerprint, manifestSha256: state.manifestSha256,
  } }), /absolute local path/);
});

test("validates composition and startup shapes", async () => {
  assert.throws(() => fixture({ mutateOptions(options) { options.platform.fetch = null; } }),
    /fetch/);
  assert.throws(() => fixture({ mutateOptions(options) {
    Object.defineProperty(options, "stdout", { enumerable: true, get: () => ({ write() {} }) });
  } }), /plain data object/);
  assert.throws(() => fixture({ consumerModules: Object.create({ inherited: true }) }),
    /plain data object/);
  assert.throws(() => fixture({ consumerModules: { [Symbol("invalid")]: true } }), /invalid/);
  const valid = fixture();
  for (const request of [null, {}, { startup: null }, { startup: {} }, {
    startup: { buildFingerprint: "invalid", manifestSha256: valid.manifestSha256 },
  }, {
    startup: { buildFingerprint, manifestSha256: "invalid" },
  }]) {
    await assert.rejects(() => valid.open(request), TypeError);
  }
});
