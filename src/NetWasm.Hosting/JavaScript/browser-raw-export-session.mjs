// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createBrowserArtifactTransport } from "./browser-artifact-transport.mjs";
import { createBrowserDeploymentManifestLoader } from "./browser-deployment-manifest-loader.mjs";
import { createBrowserRawLoader } from "./browser-raw-loader.mjs";
import { createBrowserVerifiedModuleImporter } from "./browser-verified-module-importer.mjs";
import { createExecutionRequestValidator } from "./execution-request-validator.mjs";
import { jsExportExecutionContract } from "./execution-contracts.mjs";
import { createManagedExceptionOutput } from "./managed-exception-output.mjs";
import { createOutputFinalization } from "./output-finalization.mjs";
import { createProviderExecutionComposition } from "./provider-execution-composition.mjs";
import { selectProviderKind } from "./provider-kind-selector.mjs";
import { requiredImportModules } from "./interop-manifest-reader.mjs";
import { prepareRawNetWasmInterop } from "./raw-interop-preparation.mjs";
import { openRawExportSession } from "./raw-export-session.mjs";
import { createScopeReleaseCommand } from "./scope-release-command.mjs";
import { selectProgramSidecars } from "./program-sidecar-selector.mjs";
import { createSharedSidecarReads } from "./shared-sidecar-reads.mjs";

const optionKeys = [
  "configuration", "consumerModules", "manifestUrl", "platform", "platformProviderCatalog",
  "snapshotDeploymentManifest", "stderr", "stdout",
];
// Optional: a host told of each import the program calls, as a page's idle collection is.
const optionalOptionKeys = ["observeImportCall"];
const configurationKeys = ["applicationImports", "arguments", "environment", "grants"];
const platformKeys = [
  "compileCoreModule",
  "createFilesystemScope",
  "createImports",
  "createModuleUrl",
  "createSidecarMaterializer",
  "digest",
  "fetch",
  "importModule",
  "revokeModuleUrl",
];
const openKeys = ["startup"];
const startupKeys = ["buildFingerprint", "manifestSha256"];
const builtinInteropModule = "netwasm.host.v1";
const filesystemActions = ["createFilesystemScope", "createSidecarMaterializer"];

export function createBrowserRawExportSession(options) {
  assertExactDataObject(options, optionKeys, "browser raw export-session options", optionalOptionKeys);
  const { observeImportCall } = options;
  if (observeImportCall !== undefined && typeof observeImportCall !== "function") {
    throw new TypeError("browser raw export-session import observer must be a function");
  }
  assertExactDataObject(options.configuration, configurationKeys,
    "browser raw export-session configuration");
  assertExactDataObject(options.platform, platformKeys, "browser raw export-session platform");
  for (const [name, value] of Object.entries(options.platform)) {
    // The generated entry passes no filesystem scope when the application
    // links no filesystem interface, so the bundle carries no filesystem code,
    // and no sidecar materializer, which mounts sidecars in that filesystem.
    if (filesystemActions.includes(name) && value === null) continue;
    if (typeof value !== "function") {
      throw new TypeError(`browser raw export-session platform '${name}' action is required`);
    }
  }
  if ((options.platform.createFilesystemScope === null) !== (options.platform.createSidecarMaterializer === null)) {
    throw new TypeError("browser raw export-session platform needs a sidecar materializer exactly with a filesystem scope");
  }
  const consumerModules = snapshotConsumerModules(options.consumerModules);
  const transport = createBrowserArtifactTransport({
    digest: options.platform.digest,
    fetch: options.platform.fetch,
    manifestUrl: options.manifestUrl,
  });
  const importModule = createBrowserVerifiedModuleImporter({
    createModuleUrl: options.platform.createModuleUrl,
    importModule: options.platform.importModule,
    revokeModuleUrl: options.platform.revokeModuleUrl,
  });
  const loadManifest = createBrowserDeploymentManifestLoader({
    manifestUrl: options.manifestUrl,
    platform: Object.freeze({
      digest: options.platform.digest,
      fetch: options.platform.fetch,
    }),
    snapshotManifest: options.snapshotDeploymentManifest,
  });
  const loadArtifacts = createBrowserRawLoader({
    manifestUrl: options.manifestUrl,
    platform: Object.freeze({
      compileCoreModule: options.platform.compileCoreModule,
      createModuleUrl: options.platform.createModuleUrl,
      digest: options.platform.digest,
      fetch: options.platform.fetch,
      importModule: options.platform.importModule,
      revokeModuleUrl: options.platform.revokeModuleUrl,
    }),
  });
  // The generated entry selects the providers the application links.
  const prepareProviders = createProviderExecutionComposition({
    catalog: options.platformProviderCatalog,
    createImports: options.platform.createImports,
    hashBytes: transport.hashBytes,
    importModule,
    isAbsoluteHostPath: rejectHostPath,
    readArtifact: transport.readArtifact,
    snapshotManifest: options.snapshotDeploymentManifest,
  });
  const validateRequest = createExecutionRequestValidator({
    hostDirectories: false,
    isAbsoluteHostPath: rejectHostPath,
    selectProviderKind,
  });

  return Object.freeze(async function openBrowserRawExportSession(request) {
    assertExactDataObject(request, openKeys, "browser raw export-session open request");
    const startup = snapshotStartup(request.startup);
    const output = createOutputFinalization({ stderr: options.stderr, stdout: options.stdout });
    let releaseActions = output.releaseActions.map(action => action.release);
    try {
      const hostRequest = validateRequest({
        ...options.configuration,
        buildFingerprint: startup.buildFingerprint,
        deploymentManifestSha256: startup.manifestSha256,
        schemaVersion: 1,
      });
      const manifest = await loadManifest(Object.freeze({
        expectedSha256: startup.manifestSha256,
        signal: null,
      }));
      if (manifest.buildFingerprint !== startup.buildFingerprint
          || manifest.deploymentKind !== "raw"
          || manifest.executionContract !== jsExportExecutionContract) {
        throw new TypeError("browser raw export-session deployment identity is invalid");
      }
      // The loader reads the symbols files first and the sidecar mount after it; both read through this open's
      // shared reads, so each file is read once.
      const sharedReads = createSharedSidecarReads();
      const loaded = await loadArtifacts(Object.freeze({
        artifacts: manifest.artifacts,
        sharedReads,
        signal: null,
      }));
      if (loaded.abi.target !== manifest.target) {
        throw new TypeError("browser raw export-session target is invalid");
      }
      validateConsumerModules(loaded.interopManifest, consumerModules);

      const filesystem = options.platform.createFilesystemScope === null ? null
        : options.platform.createFilesystemScope(hostRequest.grants.preopens);
      if (filesystem !== null) releaseActions.push(filesystem.dispose);
      const selection = selectProgramSidecars({
        artifacts: manifest.artifacts,
        environment: hostRequest.environment,
        runtimeFeatures: manifest.runtimeFeatures,
      });
      // A program that links no filesystem interface reads no file beside it: its names read as
      // IDs without the symbols files, and it finds no time zone but UTC's.
      if (selection !== null && filesystem !== null) {
        const materializeSidecars = options.platform.createSidecarMaterializer({
          manifestUrl: options.manifestUrl,
          platform: Object.freeze({
            digest: options.platform.digest,
            fetch: options.platform.fetch,
            mountReadOnlyFile: filesystem.mountReadOnlyFile,
          }),
        });
        const mount = await materializeSidecars(Object.freeze({ selection, sharedReads, signal: null }));
        if (mount !== null) releaseActions.push(mount.release);
      }

      const providers = await prepareProviders(Object.freeze({
        filesystem,
        manifest,
        request: hostRequest,
        signal: null,
        stderr: output.stderr,
        // An export session's calls have no standard input.
        stdin: null,
        stdout: output.stdout,
      }));
      releaseActions.push(providers.release);
      const ownedReleaseActions = releaseActions;
      releaseActions = null;
      return await openRawExportSession({
        abi: loaded.abi,
        adapter: loaded.adapter,
        instantiate: value => WebAssembly.instantiate(value.module, value.imports),
        manifest: loaded.interopManifest,
        module: loaded.module,
        prepareInterop: lifetime => prepareRawNetWasmInterop({
          ...lifetime,
          consumerModules,
          diagnosticArtifacts: loaded.diagnosticArtifacts,
          manifest: loaded.interopManifest,
          managedExceptionReporting: createManagedExceptionOutput(output.stderr),
          observeImportCall,
          runtimeModules: Object.freeze(Object.create(null)),
          stackTraceSymbols: loaded.stackTraceSymbols,
        }),
        providers: providers.rawProviders,
        releaseActions: ownedReleaseActions,
      });
    } catch (cause) {
      if (releaseActions === null) throw cause;
      const failures = await createScopeReleaseCommand(releaseActions).close();
      if (failures.length !== 0) {
        throw new AggregateError([cause, ...failures],
          "browser raw export-session startup failed");
      }
      throw cause;
    }
  });
}

function rejectHostPath() {
  return false;
}

function snapshotConsumerModules(value) {
  assertPlainDataObject(value, "browser raw export-session consumer modules");
  const modules = Object.create(null);
  for (const [moduleName, moduleValue] of Object.entries(value)) {
    if (moduleName === builtinInteropModule || selectProviderKind({ module: moduleName }) !== "application") {
      throw new TypeError(`worker JS import module '${moduleName}' is reserved`);
    }
    assertPlainDataObject(moduleValue, `worker JS import module '${moduleName}'`);
    const members = Object.create(null);
    for (const [name, member] of Object.entries(moduleValue)) {
      // A function, an object a dotted import reaches into (as "Format.wrap" reaches Format), or any other export a
      // program reads through the module JSHost.ImportAsync hands it.
      if (name.length === 0) {
        throw new TypeError(`worker JS import module '${moduleName}' is invalid`);
      }
      members[name] = member;
    }
    modules[moduleName] = Object.freeze(members);
  }
  return Object.freeze(modules);
}

// The bundled modules and those passed to open() must be exactly the modules the program imports. The message names
// both differences, so a module that never reached the bundle is found by name.
function validateConsumerModules(manifest, consumerModules) {
  const required = requiredImportModules(manifest);
  const supplied = Object.keys(consumerModules);
  const missing = [...required].filter(moduleName => !Object.hasOwn(consumerModules, moduleName)).sort();
  const unexpected = supplied.filter(moduleName => !required.has(moduleName)).sort();
  if (missing.length !== 0 || unexpected.length !== 0) {
    const parts = [];
    if (missing.length !== 0) {
      parts.push(`missing ${missing.map(name => `'${name}'`).join(", ")} (bundle it with a NetWasmJavaScriptModule item, or pass it to open() and declare it HostSupplied)`);
    }
    if (unexpected.length !== 0) {
      parts.push(`not imported by the program ${unexpected.map(name => `'${name}'`).join(", ")}`);
    }
    throw new TypeError(`JavaScript import modules do not match the program's imports: ${parts.join("; ")}`);
  }
}

function snapshotStartup(value) {
  assertExactDataObject(value, startupKeys, "browser raw export-session startup");
  for (const [name, digest] of Object.entries(value)) {
    if (typeof digest !== "string" || !/^[0-9a-f]{64}$/u.test(digest)) {
      throw new TypeError(`browser raw export-session ${name} is invalid`);
    }
  }
  return Object.freeze({
    buildFingerprint: value.buildFingerprint,
    manifestSha256: value.manifestSha256,
  });
}

function assertPlainDataObject(value, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const prototype = Object.getPrototypeOf(value);
  if (prototype !== null && prototype !== Object.prototype
      || Object.values(Object.getOwnPropertyDescriptors(value))
        .some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} must be a plain data object`);
  }
}

function assertExactDataObject(value, keys, label, optionalKeys = []) {
  assertPlainDataObject(value, label);
  const actualKeys = Object.keys(value).filter(key => !optionalKeys.includes(key)).sort();
  if (actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])) {
    throw new TypeError(`${label} shape is invalid`);
  }
}
