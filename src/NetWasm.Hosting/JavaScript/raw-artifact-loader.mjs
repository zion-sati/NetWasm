// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { createContractError } from "./contract-error.mjs";
import { createRawArtifactPlan } from "./raw-artifact-plan.mjs";
import { registerLazyPieceSource, selectLazyPieceArtifacts } from "./lazy-piece-loader.mjs";
import { runtimeFeatureIds } from "./runtime-feature-ids.mjs";
import { readOptionalStackTraceSymbols, readOptionalSymbolSidecar } from "./optional-symbol-sidecars.mjs";

const requestKeys = new Set([
  "artifacts",
  "compileModule",
  "deploymentKind",
  "hashBytes",
  "importModule",
  "readArtifact",
  "signal",
]);
const requiredRequestKeys = Object.freeze([
  "artifacts",
  "compileModule",
  "deploymentKind",
  "hashBytes",
  "importModule",
  "readArtifact",
]);
const adapterNamespaceKeys = ["createAdapter", "rawAdapterMetadata"];
// Schema 3; schema 4 adds the native callback support.
const layoutKeys = [
  "applicationStaticDataEnd",
  "importModules",
  "managedExecutableEntryPoint",
  "nativeImports",
  "runtimeFeatures",
  "schemaVersion",
  "target",
];
const entryPointKeys = ["completionShape", "parameterShape", "returnShape"];
const callbackLayoutKeys = [...layoutKeys, "nativeCallbackSupport"].sort();
const nativeImportKeys = ["entryPoint", "libraryName", "parameters", "returnType"];
const nativeCallbackSupportKeys = [
  "askingTrampolines",
  "callbacks",
  "fileName",
  "sha256",
  "temporaryApplicationExports",
  "temporaryRuntimeExports",
  "trampolines",
];
const nativeCallbackKeys = [
  "applicationExportName",
  "nativeSymbol",
  "parameters",
  "returnType",
  "runtimeGetterExportName",
  "runtimeImportSymbol",
];
const nativeValueTypes = new Set(["i32", "i64", "f32", "f64"]);
const supportedRuntimeFeatures = new Set(runtimeFeatureIds);
const digestPattern = /^[0-9a-f]{64}$/u;
const decoder = new TextDecoder("utf-8", { fatal: true });

export async function loadRawArtifacts(request = {}) {
  assertRequest(request);
  const {
    deploymentKind,
    artifacts,
    readArtifact,
    hashBytes,
    importModule,
    compileModule,
    signal = null,
  } = request;
  assertFunction(readArtifact, "raw artifact reader");
  assertFunction(hashBytes, "raw artifact hasher");
  assertFunction(importModule, "verified raw adapter importer");
  assertFunction(compileModule, "raw module compiler");
  validateSignal(signal);
  const plan = createRawArtifactPlan({ deploymentKind, artifacts });
  const lazyPieces = selectLazyPieceArtifacts(artifacts, plan.application);
  throwIfAborted(signal);

  const plannedArtifacts = [
    plan.application,
    plan.adapter,
    plan.runtimeLayout,
    plan.interopManifest,
  ];
  const verify = async artifact => {
    throwIfAborted(signal);
    const transportBytes = await readArtifact(artifact, signal);
    throwIfAborted(signal);
    if (!(transportBytes instanceof Uint8Array)) {
      throw new TypeError("raw artifact reader returned invalid bytes");
    }
    const bytes = new Uint8Array(transportBytes);
    const actualDigest = await hashBytes(new Uint8Array(bytes));
    throwIfAborted(signal);
    if (typeof actualDigest !== "string" || !digestPattern.test(actualDigest)) {
      throw new TypeError("raw artifact hasher returned an invalid digest");
    }
    if (actualDigest !== artifact.sha256) {
      // A deployment input that fails its digest is a deliberate rejection, as a contract error: its message is the
      // whole report, with no stack for the diagnostic stream.
      throw createContractError("raw artifact integrity check failed");
    }
    return Object.freeze({ artifact, bytes });
  };
  const [verifiedArtifacts, typeSymbolsArtifact, methodSymbolsArtifact] = await Promise.all([
    Promise.all(plannedArtifacts.map(verify)),
    readOptionalSymbolSidecar(plan.typeSymbols, verify, signal),
    readOptionalSymbolSidecar(plan.methodSymbols, verify, signal),
  ]);

  throwIfAborted(signal);
  const byRole = new Map(verifiedArtifacts.map(value => [value.artifact.role, value]));
  const applicationArtifact = byRole.get("application");
  const adapterArtifact = byRole.get("raw-adapter");
  const layoutArtifact = byRole.get("runtime-layout");
  const interopArtifact = byRole.get("interop-manifest");
  const runtimeLayout = parseRuntimeLayout(layoutArtifact.bytes);
  const interopManifest = parseInteropManifest(interopArtifact.bytes, runtimeLayout.target);
  // A raw module cannot read its sidecars, so its host registers the method symbols with the runtime.
  const stackTraceSymbols = readOptionalStackTraceSymbols(methodSymbolsArtifact?.bytes);
  const loadedValues = await Promise.all([
    compileModule(new Uint8Array(applicationArtifact.bytes), applicationArtifact.artifact),
    importModule(new Uint8Array(adapterArtifact.bytes), adapterArtifact.artifact),
  ]);
  throwIfAborted(signal);
  const [module, adapter] = loadedValues;
  // Pieces are read when the program asks for them, through the same reader, hasher and compiler.
  registerLazyPieceSource(module, { pieces: lazyPieces, readArtifact, hashBytes, compileModule });
  const inventory = inspectModule(module);
  const contract = supplyImportedModulesOnly(interopManifest, inventory.imports);
  validateAdapterNamespace(adapter);
  const abi = Object.freeze({
    target: runtimeLayout.target,
    entryPoint: runtimeLayout.managedExecutableEntryPoint,
    imports: inventory.imports,
    exports: inventory.exports,
  });

  const diagnosticArtifacts = typeSymbolsArtifact === undefined
    ? undefined
    : Object.freeze({ typeSymbols: typeSymbolsArtifact.bytes });
  return Object.freeze({
    abi,
    adapter,
    diagnosticArtifacts,
    interopManifest: contract,
    // The program's pieces, for a host that loads them itself.
    loadPiece: async ({ artifact }) => compileModule((await verify(artifact)).bytes, artifact),
    module,
    pieces: Object.freeze(lazyPieces.map(({ artifact }) => Object.freeze({ artifact, name: artifact.relativePath }))),
    runtimeLayout,
    stackTraceSymbols,
  });
}

// A project may declare a module that its native archives could import from.
// Only a module the final module imports is supplied, so a module for a
// feature trimming removed is neither bundled nor required.
function supplyImportedModulesOnly(manifest, imports) {
  if (!Array.isArray(manifest.importModules)) return manifest;
  const imported = new Set(imports.map(value => value.module));
  return deepFreeze({
    ...manifest,
    importModules: manifest.importModules.filter(module => imported.has(module)),
  });
}

function inspectModule(module) {
  let imports;
  let exports;
  try {
    imports = WebAssembly.Module.imports(module);
    exports = WebAssembly.Module.exports(module);
  } catch {
    throw new TypeError("raw module compiler returned an invalid module");
  }
  return projectRawModuleInventory(imports, exports);
}

export function projectRawModuleInventory(imports, exports) {
  const projectedImports = [];
  const importKindsByModule = new Map();
  for (const value of imports) {
    let importKinds = importKindsByModule.get(value.module);
    if (importKinds === undefined) {
      importKinds = new Map();
      importKindsByModule.set(value.module, importKinds);
    }
    const existingKind = importKinds.get(value.name);
    if (existingKind !== undefined) {
      if (existingKind !== value.kind) {
        throw new TypeError("raw module import identity has conflicting kinds");
      }
      continue;
    }
    importKinds.set(value.name, value.kind);
    projectedImports.push(Object.freeze({
      module: value.module,
      name: value.name,
      kind: value.kind,
    }));
  }
  return Object.freeze({
    imports: Object.freeze(projectedImports),
    exports: Object.freeze(exports.map(value => Object.freeze({
      name: value.name,
      kind: value.kind,
    }))),
  });
}

function validateAdapterNamespace(namespace) {
  if (namespace === null || typeof namespace !== "object") {
    throw new TypeError("verified raw adapter module is invalid");
  }
  const descriptors = Object.getOwnPropertyDescriptors(namespace);
  const keys = Object.keys(descriptors).sort();
  if (keys.length !== adapterNamespaceKeys.length
      || keys.some((key, index) => key !== adapterNamespaceKeys[index])
      || Object.values(descriptors).some(descriptor => !("value" in descriptor))
      || typeof namespace.createAdapter !== "function"
      || namespace.rawAdapterMetadata === null
      || typeof namespace.rawAdapterMetadata !== "object") {
    throw new TypeError("verified raw adapter module shape is invalid");
  }
}

function parseRuntimeLayout(bytes) {
  const value = parseJson(bytes, "runtime layout");
  assertExactDataObject(value, value?.schemaVersion === 4 ? callbackLayoutKeys : layoutKeys, "raw runtime layout");
  if (![3, 4].includes(value.schemaVersion) || value.target !== "wasm32" && value.target !== "wasm64"
      || !Number.isSafeInteger(value.applicationStaticDataEnd) || value.applicationStaticDataEnd < 0) {
    throw new TypeError("raw runtime layout is unsupported");
  }
  if (!Array.isArray(value.nativeImports)) throw new TypeError("raw native imports are invalid");
  for (const nativeImport of value.nativeImports) {
    assertExactDataObject(nativeImport, nativeImportKeys, "raw native import");
    if (typeof nativeImport.libraryName !== "string" || nativeImport.libraryName.trim().length === 0
        || typeof nativeImport.entryPoint !== "string" || nativeImport.entryPoint.trim().length === 0
        || !Array.isArray(nativeImport.parameters)
        || nativeImport.parameters.some(type => !nativeValueTypes.has(type))
        || nativeImport.returnType !== null && !nativeValueTypes.has(nativeImport.returnType)) {
      throw new TypeError("raw native import signature is invalid");
    }
  }
  validateRuntimeFeatures(value.runtimeFeatures);
  if (!Array.isArray(value.importModules)
      || value.importModules.some(module => typeof module !== "string" || module.length === 0)
      || new Set(value.importModules).size !== value.importModules.length) {
    throw new TypeError("raw runtime layout import modules are invalid");
  }
  if (value.schemaVersion === 4) validateNativeCallbackSupport(value.nativeCallbackSupport);
  if (value.managedExecutableEntryPoint !== null) {
    assertExactDataObject(value.managedExecutableEntryPoint, entryPointKeys, "raw entry point");
  }
  return deepFreeze(value);
}

function validateRuntimeFeatures(features) {
  if (!Array.isArray(features)) {
    throw new TypeError("raw runtime features are invalid");
  }
  let previous = null;
  for (const feature of features) {
    if (!supportedRuntimeFeatures.has(feature)
        || previous !== null && feature <= previous) {
      throw new TypeError("raw runtime features are invalid");
    }
    previous = feature;
  }
}

function validateNativeCallbackSupport(support) {
  assertExactDataObject(support, nativeCallbackSupportKeys, "raw native callback support");
  if (typeof support.fileName !== "string" || !support.fileName.endsWith(".o")
      || support.fileName.includes("/") || support.fileName.includes("\\")
      || typeof support.sha256 !== "string" || !digestPattern.test(support.sha256)
      || !Array.isArray(support.callbacks) || !Array.isArray(support.trampolines)
      || !Array.isArray(support.askingTrampolines)
      || support.callbacks.length === 0 && support.trampolines.length === 0
      || !Array.isArray(support.temporaryApplicationExports)
      || !Array.isArray(support.temporaryRuntimeExports)) {
    throw new TypeError("raw native callback support is invalid");
  }
  for (const callback of support.callbacks) {
    assertExactDataObject(callback, nativeCallbackKeys, "raw native callback");
    if (![callback.nativeSymbol, callback.runtimeImportSymbol,
      callback.applicationExportName].every(isValidNativeName)
        || callback.runtimeGetterExportName !== null
          && !isValidNativeName(callback.runtimeGetterExportName)
        || !Array.isArray(callback.parameters)
        || callback.parameters.some(type => !nativeValueTypes.has(type))
        || callback.returnType !== null && !nativeValueTypes.has(callback.returnType)) {
      throw new TypeError("raw native callback signature is invalid");
    }
  }
  const applicationExports = support.callbacks
    .filter(callback => callback.nativeSymbol !== callback.applicationExportName)
    .map(callback => callback.applicationExportName);
  const applicationIdentities = support.callbacks
    .map(callback => callback.applicationExportName);
  // The unmanaged calli trampolines follow the callback getters (issue 226).
  const runtimeExports = [...support.callbacks
    .map(callback => callback.runtimeGetterExportName)
    .filter(name => name !== null), ...support.trampolines];
  const linkerSymbols = support.callbacks.flatMap(callback => [
    callback.runtimeImportSymbol,
    ...(callback.nativeSymbol === callback.runtimeImportSymbol
      ? []
      : [callback.nativeSymbol]),
    ...(callback.runtimeGetterExportName === null
      ? []
      : [callback.runtimeGetterExportName]),
  ]).concat(support.trampolines);
  const askingTrampolines = support.trampolines.filter(name => support.askingTrampolines.includes(name));
  if (!sameUniqueNames(support.askingTrampolines, askingTrampolines)
      || !sameUniqueNames(support.temporaryApplicationExports, applicationExports)
      || !sameUniqueNames(support.temporaryRuntimeExports, runtimeExports)
      || new Set(applicationIdentities).size !== applicationIdentities.length
      || new Set(linkerSymbols).size !== linkerSymbols.length) {
    throw new TypeError("raw native callback support is inconsistent");
  }
}

function sameUniqueNames(actual, expected) {
  return actual.length === expected.length
    && actual.every((value, index) => isValidNativeName(value) && value === expected[index])
    && new Set(actual).size === actual.length;
}

function isValidNativeName(value) {
  return typeof value === "string" && value.trim().length > 0 && !/[\0\r\n]/u.test(value);
}

function parseInteropManifest(bytes, target) {
  const value = parseJson(bytes, "interop manifest");
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || value.version !== 2 || value.target !== target) {
    throw new TypeError("raw interop manifest does not match the runtime layout");
  }
  return deepFreeze(value);
}

function parseJson(bytes, label) {
  try {
    return JSON.parse(decoder.decode(bytes));
  } catch {
    throw new TypeError(`raw ${label} JSON is invalid`);
  }
}

function deepFreeze(value) {
  if (value !== null && typeof value === "object" && !Object.isFrozen(value)) {
    for (const child of Object.values(value)) deepFreeze(child);
    Object.freeze(value);
  }
  return value;
}

function assertRequest(request) {
  if (request === null || typeof request !== "object" || Array.isArray(request)
      || Object.getOwnPropertySymbols(request).length !== 0) {
    throw new TypeError("raw artifact loading request is invalid");
  }
  const prototype = Object.getPrototypeOf(request);
  const descriptors = Object.getOwnPropertyDescriptors(request);
  const keys = Object.keys(descriptors);
  if (prototype !== null && prototype !== Object.prototype
      || keys.some(key => !requestKeys.has(key))
      || requiredRequestKeys.some(key => !Object.hasOwn(descriptors, key))
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError("raw artifact loading request shape is invalid");
  }
}

function assertExactDataObject(value, keys, label) {
  if (value === null || typeof value !== "object" || Array.isArray(value)
      || Object.getOwnPropertySymbols(value).length !== 0) {
    throw new TypeError(`${label} is invalid`);
  }
  const prototype = Object.getPrototypeOf(value);
  const descriptors = Object.getOwnPropertyDescriptors(value);
  const actualKeys = Object.keys(descriptors).sort();
  if (prototype !== null && prototype !== Object.prototype
      || actualKeys.length !== keys.length
      || actualKeys.some((key, index) => key !== keys[index])
      || Object.values(descriptors).some(descriptor => !descriptor.enumerable || !("value" in descriptor))) {
    throw new TypeError(`${label} shape is invalid`);
  }
}

function assertFunction(value, label) {
  if (typeof value !== "function") throw new TypeError(`${label} is required`);
}

function validateSignal(signal) {
  if (signal !== null && (typeof signal.aborted !== "boolean"
      || typeof signal.addEventListener !== "function"
      || typeof signal.removeEventListener !== "function")) {
    throw new TypeError("raw artifact signal must be an AbortSignal");
  }
}

function throwIfAborted(signal) {
  if (!signal?.aborted) return;
  const error = new Error("Raw artifact loading was cancelled by the caller.");
  error.name = "AbortError";
  throw error;
}
