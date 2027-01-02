// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import { readFile } from "node:fs/promises";
import { readExceptionClause } from "./exception-metadata.mjs";
import { createRefreshableDataView } from "./refreshable-data-view.mjs";
import { createDeclaredOracleImports } from "./declared-oracle-imports.mjs";
import { loadOracleLibm } from "./oracle-libm.mjs";
import { addUnprovidedWasiImports } from "./unprovided-wasi-imports.mjs";
import { readRuntimeTypeTable } from "./runtime-type-table.cjs";

// Output the guest writes, captured into the observation (declared first: the run starts
// before the rest of the module is evaluated).
var capturedStdout = [];
var capturedStderr = [];

var [modulePath, inputText, target = "wasm32", staticDataEndOrConfiguration,
  explicitHostConfigurationPath] =
  process.argv.slice(2);
var batched = inputText?.startsWith("@") ?? false;
var inputs = batched
  ? JSON.parse(await readFile(inputText.slice(1), "utf8"))
  : [Number.parseInt(inputText, 10)];
if (!modulePath || inputText === undefined) {
  throw new Error("usage: netwasm-oracle.mjs <module.wasm> <input> [wasm32|wasm64]");
}
var memory64 = target === "wasm64";
var hasExplicitStaticDataEnd = /^\d+$/.test(staticDataEndOrConfiguration ?? "");
var staticDataEndText = hasExplicitStaticDataEnd
  ? staticDataEndOrConfiguration
  : "0";
var hostConfigurationPath = hasExplicitStaticDataEnd
  ? explicitHostConfigurationPath
  : staticDataEndOrConfiguration;
var staticDataEnd = Number.parseInt(staticDataEndText, 10);
if (!Number.isSafeInteger(staticDataEnd) || staticDataEnd < 0) {
  throw new Error(`invalid static data end '${staticDataEndText}'`);
}
var initialMemoryPages = Math.max(1, Math.ceil(staticDataEnd / 65536));
var createTargetMemory = () => new WebAssembly.Memory(memory64
  ? { initial: BigInt(initialMemoryPages), address: "i64" }
  : { initial: initialMemoryPages, maximum: 65535 });
var hostConfiguration = hostConfigurationPath
  ? JSON.parse(await readFile(hostConfigurationPath, "utf8"))
  : {};

var memory = createTargetMemory();
var heap = 16;
var runtimeInitialized = false;
var lastException = 0;
var terminalExceptionTypeId = null;
var terminalExceptionStackTrace = null;
var departedExceptionFrame = null;
var filterSearchFloor = 0;
var application;
var wasiEnvironmentReads = 0;
var wasiPreopenReads = 0;
var wasiEnvironmentResult = null;
var wasiEnvironmentLength = null;
var wasiOpenCalls = 0;
var wasiReadCalls = 0;
var hostPhase = "initialization";
var typeBases = new Map();
var typeSizes = new Map();
var typeAssignable = new Map();
var typeInterfaces = new Set();
var valueTypeSizes = new Map();
var valueTypePayloadOffsets = new Map();
// Whether a type's fields, a value type's fields or an array type's elements
// hold references, which Marshal.IsPinnable asks of the runtime.
var typeReferences = new Map();
var valueTypeReferences = new Map();
var arrayElementReferences = new Map();
var typeObjects = new Map();
var exceptionFrames = [];
var stackTraceFrames = [];
var stackTraceSymbols = new Map();
var stackTraceExceptionFieldOffset = null;
var stackTraceStringTypeId = 0;
var weakHandles = [];
var ephemeronHandles = [null];
var strongHandles = [];
var gcHandles = [null];
var runtimeRandomState = 0n;
var zero = () => 0;
var zeroAddress = () => memory64 ? 0n : 0;
var asAddress = value => memory64 ? BigInt(value) : value;
// A wasm32 address of 2 GiB or more arrives as a negative i32; the bump heap reaches it in long programs.
var asNumber = value => typeof value === "bigint" ? Number(value) : value >>> 0;
var plus = (value, offset) => memory64
  ? value + BigInt(offset)
  : value + offset;
var raw = size => {
  size = Number(size);
  var pointer = heap;
  // Not `& ~3`: JavaScript's bitwise operators wrap at 2 GiB, and this bump heap never collects.
  heap = Math.ceil((heap + size) / 4) * 4;
  var pages = Math.ceil(heap / 65536);
  var current = memory.buffer.byteLength / 65536;
  if (pages > current) memory.grow(memory64
    ? BigInt(pages - current)
    : pages - current);
  return asAddress(pointer);
};
var valueEnter = size => raw(Math.max(memory64 ? 8 : 4, Number(size)));
// A landing pad's stack-trace depth: -1 when the program records none.
var unwindStackTrace = depth => {
  if (depth === -1) return;
  if (depth > stackTraceFrames.length) {
    throw new Error("a protected block's marks outlived its stack-trace frames");
  }
  stackTraceFrames.length = depth;
};
var rootEnter = count => {
  var slotSize = memory64 ? 8 : 4;
  var frame = raw(slotSize + count * slotSize);
  var view = createRefreshableDataView(memory);
  view.setInt32(asNumber(frame), 0, true);
  for (var index = 0; index < count; index++) {
    var slot = plus(frame, (memory64 ? 8 : 4) + index * slotSize);
    if (memory64) view.setBigInt64(asNumber(slot), 0n, true);
    else view.setInt32(asNumber(slot), 0, true);
  }
  return plus(frame, memory64 ? 8 : 4);
};
var componentReallocate = (oldAddress, oldSize, alignment, newSize) => {
  oldAddress = asNumber(oldAddress);
  oldSize = Number(oldSize);
  alignment = Number(alignment);
  newSize = Number(newSize);
  if (newSize === 0) return zeroAddress();
  if (alignment <= 0 || (alignment & (alignment - 1)) !== 0) {
    throw new Error("invalid component alignment");
  }
  var allocated = asNumber(raw(newSize + alignment - 1));
  var aligned = (allocated + alignment - 1) & ~(alignment - 1);
  if (oldAddress) {
    var count = Math.min(oldSize, newSize);
    new Uint8Array(memory.buffer, aligned, count).set(
      new Uint8Array(memory.buffer, oldAddress, count));
  }
  return asAddress(aligned);
};
var randomByte = 0;
var wasiRandom = {
  "get-random-u64"() {
    return BigInt(++randomByte);
  },
  "get-random-bytes"(length, result) {
    var count = Number(length);
    var address = componentReallocate(0, 0, 1, count);
    var bytes = new Uint8Array(memory.buffer, asNumber(address), count);
    for (var index = 0; index < count; index++) bytes[index] = (++randomByte) & 255;
    var view = createRefreshableDataView(memory);
    writeAddress(view, result, 0, address);
    writeAddress(view, result, memory64 ? 8 : 4, count);
  },
};
var writeAddress = (view, address, offset, value) => {
  if (memory64) view.setBigUint64(asNumber(plus(address, offset)), BigInt(value), true);
  else view.setUint32(asNumber(plus(address, offset)), Number(value), true);
};
var lowerBytes = bytes => {
  if (bytes.length === 0) return asAddress(1);
  var address = raw(bytes.length);
  new Uint8Array(memory.buffer, asNumber(address), bytes.length).set(bytes);
  return address;
};
var lowerText = value => lowerBytes(new TextEncoder().encode(value));
var environmentEntries = () => Object.entries(hostConfiguration.environment ?? {});
// A process exit ends the run, and its exit code is the program's result, as desktop
// .NET reports an int Main's.
class ProcessExit {
  constructor(code) {
    this.code = code;
  }
}
var wasiExit = {
  exit(isError) {
    throw new ProcessExit(isError ? 1 : 0);
  },
  "exit-with-code"(code) {
    throw new ProcessExit(code);
  },
};
var wasiEnvironment = {
  "get-environment"(result) {
    wasiEnvironmentReads++;
    wasiEnvironmentResult = result === undefined ? "undefined" : String(result);
    var entries = environmentEntries();
    var addressSize = memory64 ? 8 : 4;
    var stride = addressSize * 4;
    var elements = entries.length === 0
      ? asAddress(addressSize)
      : raw(entries.length * stride);
    var view = createRefreshableDataView(memory);
    for (var index = 0; index < entries.length; index++) {
      var element = plus(elements, index * stride);
      var name = new TextEncoder().encode(entries[index][0]);
      var value = new TextEncoder().encode(entries[index][1]);
      writeAddress(view, element, 0, lowerBytes(name));
      writeAddress(view, element, addressSize, name.length);
      writeAddress(view, element, addressSize * 2, lowerBytes(value));
      writeAddress(view, element, addressSize * 3, value.length);
    }
    writeAddress(view, result, 0, elements);
    writeAddress(view, result, addressSize, entries.length);
    wasiEnvironmentLength = entries.length;
  },
  // With inputArgument, a program's single argument (after its name) is the input it runs with.
  "get-arguments"(result) {
    var argumentList = inputArgument ? ["application", String(currentInput)] : [];
    var addressSize = memory64 ? 8 : 4;
    var stride = addressSize * 2;
    var elements = argumentList.length === 0
      ? asAddress(addressSize)
      : raw(argumentList.length * stride);
    var view = createRefreshableDataView(memory);
    for (var index = 0; index < argumentList.length; index++) {
      var element = plus(elements, index * stride);
      var text = new TextEncoder().encode(argumentList[index]);
      writeAddress(view, element, 0, lowerBytes(text));
      writeAddress(view, element, addressSize, text.length);
    }
    writeAddress(view, result, 0, elements);
    writeAddress(view, result, addressSize, argumentList.length);
  },
  // option<string>: the oracle gives no initial working directory.
  "get-initial-cwd"(result) {
    createRefreshableDataView(memory).setUint8(asNumber(result), 0);
  },
};
// The program's sidecars, mounted under /netwasm-sidecars as a NetWasm host mounts them; the oracle serves
// each by its suffix and records the names the program opened.
var sidecarFiles = new Map();
for (var [suffix, path] of [
  [".tz-info", hostConfiguration.timeZoneAssetPath],
  [".type-symbols", hostConfiguration.typeSymbolsPath],
  [".method-symbols", hostConfiguration.methodSymbolsPath],
]) {
  if (path) sidecarFiles.set(suffix, await readFile(path));
}
var sidecarOpens = [];
// A host whose program cannot read its sidecars (no Component Model event loop) registers the method-symbols
// file's frames with the runtime itself, as NetWasm's raw JavaScript host does.
function readMethodSymbols(bytes) {
  var view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  if (view.getUint32(0, true) !== 0x5953574E || view.getUint16(4, true) !== 1 || view.getUint16(6, true) !== 2) {
    throw new Error("invalid method-symbols sidecar");
  }
  var count = view.getInt32(72, true);
  var characters = 80 + count * 12;
  var symbols = [];
  for (var entry = 0; entry < count; entry++) {
    var field = 80 + entry * 12;
    var offset = view.getInt32(field + 4, true);
    var length = view.getInt32(field + 8, true);
    var name = "";
    for (var index = 0; index < length; index++) {
      name += String.fromCharCode(view.getUint16(characters + (offset + index) * 2, true));
    }
    symbols.push([view.getInt32(field, true), name]);
  }
  return symbols;
}
var hostMethodSymbols = sidecarFiles.has(".method-symbols") && hostConfiguration.hostRegistersMethodSymbols !== false
  ? readMethodSymbols(sidecarFiles.get(".method-symbols"))
  : [];
// A callback-lifted entry (an asynchronous Main) returns a callback code; the oracle delivers its
// waitable set's events until EXIT, then reads Main's exit code.
var callbackEntry = hostConfiguration.callbackEntry === true;
var inputArgument = hostConfiguration.inputArgument === true;
var currentInput = null;
var entryExportName = hostConfiguration.entryExportName ?? "run";
var entryInvocationCount = hostConfiguration.entryInvocationCount ?? 1;
if (!Number.isInteger(entryInvocationCount) || entryInvocationCount < 1) {
  throw new Error("entry invocation count must be a positive integer");
}
var descriptors = new Map();
var nextDescriptor = 2;
var wasiPreopens = {
  "get-directories"(result) {
    wasiPreopenReads++;
    var addressSize = memory64 ? 8 : 4;
    var view = createRefreshableDataView(memory);
    if (sidecarFiles.size === 0) {
      writeAddress(view, result, 0, asAddress(addressSize));
      writeAddress(view, result, addressSize, 0);
      return;
    }
    var elements = raw(addressSize * 3);
    var path = new TextEncoder().encode("/netwasm-sidecars");
    view.setInt32(asNumber(elements), 1, true);
    writeAddress(view, elements, addressSize, lowerBytes(path));
    writeAddress(view, elements, addressSize * 2, path.length);
    writeAddress(view, result, 0, elements);
    writeAddress(view, result, addressSize, 1);
  },
};
// WASI 0.3 streams, futures, waitable sets and subtasks share one handle table.
// The oracle completes every operation at once: a copy finishes immediately, a
// subtask has returned when its async-lowered call does, and simulated time
// makes every wait-for return at once, so no program ever needs to wait.
var componentHandles = new Map();
var nextComponentHandle = 1;
var newComponentHandle = value => {
  var handle = nextComponentHandle++;
  componentHandles.set(handle, value);
  return handle;
};
var componentBuiltIns = {
  "[waitable-set-new]": () => newComponentHandle({ kind: "waitable-set" }),
  "[waitable-join]"() {},
  "[waitable-set-wait]"() {
    if (openStarted) return 0;
    throw new Error("the oracle completes every operation, so no waitable has an event");
  },
  "[subtask-drop]"(handle) { componentHandles.delete(handle); forgetWait(handle); },
  "[subtask-cancel]"(handle) {
    var state = componentHandles.get(handle)?.neverStarted ? 3 : 4;
    componentHandles.delete(handle);
    forgetWait(handle);
    return state;
  },
  // The oracle has no other work to run: a yield returns at once, not cancelled.
  "[thread-yield]"() { return 0; },
};
var subtaskReturned = 2;
// A file named "later" is one that the host is still opening: a wait for it reports no event, as in NetWasm's JavaScript
// hosts, which cannot stop the program.
var openStarted = false;
var copyCompleted = 0;
var copyDropped = 1;
var wasiFilesystem = {
  "[method]descriptor.read-via-stream"(handle, offset, result) {
    wasiReadCalls++;
    var bytes = descriptors.get(handle) ?? new Uint8Array(0);
    var view = createRefreshableDataView(memory);
    view.setInt32(asNumber(result), newComponentHandle({ bytes, position: Number(offset) }), true);
    view.setInt32(asNumber(plus(result, 4)), newComponentHandle({ kind: "future" }), true);
  },
  "[resource-drop]descriptor"(handle) {
    descriptors.delete(handle);
  },
};
var wasiFilesystemBuiltIns = {
  // open-at's parameters: descriptor, path-flags, path (address and length, pointer-sized
  // at 8), open-flags and descriptor-flags; the result's payload lies at the pointer width.
  "[async-lower][method]descriptor.open-at"(parameters, result) {
    wasiOpenCalls++;
    var view = createRefreshableDataView(memory);
    var width = memory64 ? 8 : 4;
    var readAddress = offset => memory64
      ? Number(view.getBigUint64(asNumber(plus(parameters, offset)), true))
      : view.getUint32(asNumber(plus(parameters, offset)), true);
    var directoryHandle = view.getInt32(asNumber(parameters), true);
    var pathAddress = readAddress(8);
    var pathLength = readAddress(8 + width);
    var path = new TextDecoder().decode(new Uint8Array(memory.buffer, pathAddress, pathLength));
    if (path === "later") {
      openStarted = true;
      return newComponentHandle({ kind: "subtask" }) * 16 + subtaskStarted;
    }
    var suffix = [...sidecarFiles.keys()].find(name => path.endsWith(name));
    if (directoryHandle !== 1 || path.includes("/") || suffix === undefined) {
      view.setUint8(asNumber(result), 1);
      view.setInt32(asNumber(plus(result, width)), 44, true);
      return subtaskReturned;
    }
    sidecarOpens.push(path);
    var descriptor = nextDescriptor++;
    descriptors.set(descriptor, sidecarFiles.get(suffix));
    view.setUint8(asNumber(result), 0);
    view.setInt32(asNumber(plus(result, width)), descriptor, true);
    return subtaskReturned;
  },
  "[async-lower][stream-read-0][method]descriptor.read-via-stream"(readable, buffer, length) {
    var stream = componentHandles.get(readable);
    var count = Math.min(Number(length), stream.bytes.length - stream.position);
    if (count <= 0) return copyDropped;
    new Uint8Array(memory.buffer, asNumber(buffer), count)
      .set(stream.bytes.subarray(stream.position, stream.position + count));
    stream.position += count;
    return count * 16 + copyCompleted;
  },
  "[stream-drop-readable-0][method]descriptor.read-via-stream"(readable) {
    componentHandles.delete(readable);
  },
  "[async-lower][future-read-1][method]descriptor.read-via-stream"(_future, result) {
    createRefreshableDataView(memory).setUint8(asNumber(result), 0);
    return copyCompleted;
  },
  "[future-drop-readable-1][method]descriptor.read-via-stream"(future) {
    componentHandles.delete(future);
  },
};
// wasi:cli/stderr: the oracle keeps what the program writes, for observations.
var standardError = "";
var wasiStderr = {
  "write-via-stream"(readable) {
    componentHandles.get(readable).sink = true;
    return newComponentHandle({ kind: "future" });
  },
};
var wasiStderrBuiltIns = {
  "[stream-new-0]write-via-stream"() {
    var readable = newComponentHandle({ kind: "stream" });
    var writable = newComponentHandle({ kind: "stream-writer", readable });
    return (BigInt(writable) << 32n) | BigInt(readable);
  },
  "[async-lower][stream-write-0]write-via-stream"(_writable, contents, length) {
    standardError += new TextDecoder().decode(
      new Uint8Array(memory.buffer, asNumber(contents), Number(length)).slice());
    return Number(length) * 16 + copyCompleted;
  },
  "[stream-drop-writable-0]write-via-stream"(writable) { componentHandles.delete(writable); },
  "[async-lower][future-read-1]write-via-stream"(_future, result) {
    createRefreshableDataView(memory).setUint8(asNumber(result), 0);
    return copyCompleted;
  },
  "[future-drop-readable-1]write-via-stream"(future) { componentHandles.delete(future); },
};
// The wall clock reads 1970-01-01T00:00:00.123Z, so runs repeat exactly, unless NETWASM_ORACLE_SYSTEM_CLOCK=host asks
// for the host's time (a comparison with desktop .NET over behavior that depends on the current date).
var hostSystemClock = process.env.NETWASM_ORACLE_SYSTEM_CLOCK === "host";
var wasiSystemClock = {
  now(result) {
    var view = createRefreshableDataView(memory);
    var milliseconds = hostSystemClock ? BigInt(Date.now()) : 123n;
    view.setBigUint64(asNumber(result), milliseconds / 1000n, true);
    view.setUint32(asNumber(plus(result, 8)), Number(milliseconds % 1000n) * 1000000, true);
  },
};
// Simulated time: a wait-for subtask starts and is due after its duration. A callback-lifted
// entry receives due subtasks in due order, and delivering one moves the monotonic clock to it,
// so no program waits in real time.
var clockOffset = 0n;
var pendingWaits = [];
var subtaskStarted = 1;
var wasiMonotonicClock = { now: () => process.hrtime.bigint() + clockOffset };
var wasiMonotonicClockBuiltIns = {
  "[async-lower]wait-for"(duration) {
    var handle = newComponentHandle({ kind: "subtask" });
    pendingWaits.push({ handle, due: wasiMonotonicClock.now() + BigInt(duration) });
    return handle * 16 + subtaskStarted;
  },
};
var forgetWait = handle => {
  pendingWaits = pendingWaits.filter(wait => wait.handle !== handle);
};
var takeDueWait = () => {
  if (pendingWaits.length === 0) {
    throw new Error("the callback-lifted entry waits, but nothing it waits for is pending");
  }
  var next = pendingWaits.reduce((earliest, wait) => wait.due < earliest.due ? wait : earliest);
  forgetWait(next.handle);
  var now = wasiMonotonicClock.now();
  if (next.due > now) clockOffset += next.due - now;
  return next.handle;
};
var callbackExit = 0;
var callbackWait = 2;
var subtaskEvent = 1;
var nativeSizes = new Map();
// The runtime's native allocator is malloc: a size is unsigned (one with the top bit set arrives as a negative i32 or
// i64), and a request the memory cannot grow to hold returns null, which the program throws OutOfMemoryException for.
var asSize = value => typeof value === "bigint" ? Number(BigInt.asUintN(64, value)) : value >>> 0;
var nativeRaw = count => {
  var start = heap;
  try {
    var pointer = asNumber(raw(count));
    // Node 26 truncates a memory64 grow's delta to its low 32 bits, so a grow of 2^32 pages or more can succeed
    // without growing enough: the allocation stands only if the memory holds it.
    if (memory.buffer.byteLength >= heap) return pointer;
  } catch (error) {
    if (!(error instanceof RangeError)) throw error;
  }
  heap = start;
  return null;
};
var nativeAlloc = size => {
  var count = Math.max(1, asSize(size));
  var allocation = nativeRaw(count);
  if (allocation === null) return zeroAddress();
  var pointer = asAddress(allocation);
  nativeSizes.set(pointer, count);
  return pointer;
};
var nativeRealloc = (oldAddress, size) => {
  var pointer = nativeAlloc(size);
  if (pointer === zeroAddress()) return pointer;
  if (oldAddress !== zeroAddress()) {
    var count = Math.min(nativeSizes.get(oldAddress) ?? 0, asSize(size));
    new Uint8Array(memory.buffer, asNumber(pointer), count).set(
      new Uint8Array(memory.buffer, asNumber(oldAddress), count));
    nativeSizes.delete(oldAddress);
  }
  return pointer;
};
var nativeAlignedAlloc = (size, alignment) => {
  var value = Number(alignment);
  if (value <= 0 || (value & (value - 1)) !== 0) return zeroAddress();
  var count = Math.max(1, asSize(size));
  var allocation = nativeRaw(count + value - 1);
  if (allocation === null) return zeroAddress();
  var aligned = (allocation + value - 1) & ~(value - 1);
  var pointer = asAddress(aligned);
  nativeSizes.set(pointer, count);
  return pointer;
};
var nativeAlignedRealloc = (oldAddress, size, alignment) => {
  var pointer = nativeAlignedAlloc(size, alignment);
  if (pointer === zeroAddress()) return pointer;
  if (oldAddress !== zeroAddress()) {
    var count = Math.min(nativeSizes.get(oldAddress) ?? 0, asSize(size));
    new Uint8Array(memory.buffer, asNumber(pointer), count).set(
      new Uint8Array(memory.buffer, asNumber(oldAddress), count));
    nativeSizes.delete(oldAddress);
  }
  return pointer;
};
const cloneArrayTypes = new Set();
// The runtime type table (RuntimeTypeTableEncoder), decoded as it is registered, as the runtime does.
function registerTypes(table) {
  for (const entry of readRuntimeTypeTable(new Uint8Array(memory.buffer), asNumber(table))) {
    typeBases.set(entry.type, entry.base);
    typeSizes.set(entry.type, entry.size);
    typeAssignable.set(entry.type, entry.assignable);
    if (entry.isInterface) typeInterfaces.add(entry.type);
    typeReferences.set(entry.type, entry.references);
    if (entry.value) {
      valueTypeSizes.set(entry.type, entry.value.size);
      valueTypePayloadOffsets.set(entry.type, entry.value.payload);
      valueTypeReferences.set(entry.type, entry.value.references);
    }
  }
}

const cloneStringTypes = new Set();
// Zero when memory cannot grow to hold the object, as the runtime's allocators return it and compiled code turns it
// into OutOfMemoryException. Memory.grow from JavaScript throws where the memory.grow instruction returns -1.
var tryAllocate = (size, type) => {
  if (!typeBases.has(type)) {
    throw new Error(`allocation used unregistered type ${type}`);
  }
  var start = heap;
  var pointer;
  try {
    pointer = raw(size);
  } catch (error) {
    if (!(error instanceof RangeError)) throw error;
    heap = start;
    return zeroAddress();
  }
  createRefreshableDataView(memory).setInt32(asNumber(pointer), type, true);
  return pointer;
};
// For the host's own objects, which nothing turns into OutOfMemoryException.
var allocate = (size, type) => {
  var pointer = tryAllocate(size, type);
  if (pointer == 0) throw new RangeError(`no memory for a ${size}-byte object`);
  return pointer;
};
// The longest one-dimensional array and string .NET allocates, as the runtime's NETWASM_ARRAY_MAX_LENGTH and
// NETWASM_STRING_MAX_LENGTH: longer is zero, and so OutOfMemoryException, as on .NET.
var arrayMaxLength = 0x7FFFFFC7;
var stringMaxLength = 0x3FFFFFDF;
var allocateString = (value, length, type) => {
  cloneStringTypes.add(type);
  if (length < 0 || length > stringMaxLength) return zeroAddress();
  var header = memory64 ? 12 : 8;
  // The characters and the NUL after them, as the runtime allocates a string.
  var pointer = tryAllocate(header + (length + 1) * 2, type);
  if (pointer == 0) return pointer;
  var view = createRefreshableDataView(memory);
  view.setInt32(asNumber(plus(pointer, memory64 ? 8 : 4)), length, true);
  for (var index = 0; index < length; index++) {
    view.setUint16(asNumber(plus(pointer, header + index * 2)), value, true);
  }
  view.setUint16(asNumber(plus(pointer, header + length * 2)), 0, true);
  return pointer;
};
var allocateText = (text, type) => {
  var pointer = allocateString(0, text.length, type);
  if (pointer == 0) throw new RangeError(`no memory for a ${text.length}-character string`);
  var header = memory64 ? 12 : 8;
  var view = createRefreshableDataView(memory);
  for (var index = 0; index < text.length; index++) {
    view.setUint16(asNumber(plus(pointer, header + index * 2)),
      text.charCodeAt(index), true);
  }
  return pointer;
};
var getTypeObject = (semantic, type) => {
  if (typeObjects.has(semantic)) return typeObjects.get(semantic);
  var pointer = allocate(memory64 ? 16 : 8, type);
  createRefreshableDataView(memory).setInt32(
    asNumber(plus(pointer, memory64 ? 8 : 4)), semantic, true);
  typeObjects.set(semantic, pointer);
  return pointer;
};
// The compiler's static Type objects become their types' objects.
var registerTypeObjects = (first, count, stride) => {
  var view = createRefreshableDataView(memory);
  for (var index = 0; index < count; index++) {
    var object = plus(first, index * stride);
    typeObjects.set(view.getInt32(asNumber(plus(object, memory64 ? 8 : 4)), true), object);
  }
};
// A reference bitmap's bit i is bit i % 8 of its byte i / 8, whatever its word size.
var allocateArray = (
  length,
  type,
  elementType,
  size = memory64 ? 8 : 4) => {
  cloneArrayTypes.add(type);
  arrayElementReferences.set(type,
    !valueTypeSizes.has(elementType) || valueTypeReferences.get(elementType) === true);
  // The elements follow the array's fields, as the runtime keeps them, so
  // compiled code finds them without reading the data pointer.
  var header = memory64 ? 32 : 16;
  var bytes = header + Math.max(4, length * size);
  // Past the address space is zero too, as the runtime refuses a size it cannot address.
  if (length < 0 || length > arrayMaxLength || (!memory64 && bytes > 0xFFFFFFFF)) return zeroAddress();
  var pointer = tryAllocate(bytes, type);
  if (pointer == 0) return pointer;
  var data = plus(pointer, header);
  var view = createRefreshableDataView(memory);
  view.setInt32(asNumber(plus(pointer, memory64 ? 8 : 4)), length, true);
  if (memory64) {
    view.setBigInt64(asNumber(plus(pointer, 16)), data, true);
    view.setInt32(asNumber(plus(pointer, 24)), elementType, true);
  } else {
    view.setInt32(asNumber(plus(pointer, 8)), data, true);
    view.setInt32(asNumber(plus(pointer, 12)), elementType, true);
  }
  return pointer;
};
var allocateRectangularArray = (rank, dimensions, type, element, size, references, bounded = false) => {
  if (rank <= 0 || rank > 32) return zeroAddress();
  arrayElementReferences.set(type, Boolean(references) || valueTypeReferences.get(element) === true);
  const view = createRefreshableDataView(memory);
  const dimensionAddress = asNumber(dimensions);
  const lengths = [];
  let total = 1;
  let stride = 1;
  // As the runtime and CoreCLR, first dimension to last: a negative length (1)
  // and, with lower bounds, a last index past int.MaxValue (2) fail where they
  // are met, as does an element count past 32 bits (0, out of memory); a
  // length past Array.MaxLength is out of memory once every dimension passed.
  // The failure goes into the first length.
  let failure = -1;
  let pastMaxLength = false;
  for (let dimension = 0; dimension < rank && failure < 0; dimension++) {
    const length = view.getInt32(dimensionAddress + dimension * 4, true);
    lengths[dimension] = length;
    if (length < 0) { failure = 1; break; }
    if (length > 0x7FFFFFC7) pastMaxLength = true;
    if (bounded && length > 0 &&
        view.getInt32(dimensionAddress + (rank + dimension) * 4, true) + length - 1 > 0x7FFFFFFF) { failure = 2; break; }
    total *= length;
    if (total > 0xFFFFFFFF) failure = 0;
  }
  if (failure < 0 && pastMaxLength) failure = 0;
  if (failure >= 0) {
    view.setInt32(dimensionAddress, failure, true);
    return zeroAddress();
  }
  // As in the runtime, every shape has room for its lower bounds, which stay
  // zero without bounds; compiled code reads them there.
  const shape = raw(rank * 12);
  const elements = total === 0
    ? zeroAddress()
    : raw(total * (references ? (memory64 ? 8 : 4) : size));
  cloneArrayTypes.add(type);
  const array = allocate(memory64 ? 40 : 24, type);
  const output = createRefreshableDataView(memory);
  for (let dimension = rank - 1; dimension >= 0; dimension--) {
    const length = lengths[dimension];
    output.setInt32(asNumber(plus(shape, dimension * 8)), length, true);
    output.setInt32(asNumber(plus(shape, dimension * 8 + 4)), stride, true);
    stride *= length;
    if (bounded) output.setInt32(asNumber(plus(shape, rank * 8 + dimension * 4)),
      view.getInt32(dimensionAddress + (rank + dimension) * 4, true), true);
  }
  output.setInt32(asNumber(plus(array, memory64 ? 8 : 4)), total, true);
  if (memory64) {
    output.setBigInt64(asNumber(plus(array, 16)), elements, true);
    output.setInt32(asNumber(plus(array, 24)), element, true);
    output.setInt32(asNumber(plus(array, 28)), bounded ? rank | 0x80000000 : rank, true);
    output.setBigInt64(asNumber(plus(array, 32)), shape, true);
  } else {
    output.setInt32(asNumber(plus(array, 8)), asNumber(elements), true);
    output.setInt32(asNumber(plus(array, 12)), element, true);
    output.setInt32(asNumber(plus(array, 16)), bounded ? rank | 0x80000000 : rank, true);
    output.setInt32(asNumber(plus(array, 20)), asNumber(shape), true);
  }
  return array;
};
var isTypeAssignable = (type, target) => {
  while (type) {
    if (type === target || typeAssignable.get(type)?.has(target)) return 1;
    type = typeBases.get(type) || 0;
  }
  return 0;
};
// Shared arrays (the runtime's register_shared_arrays): their type ids by shape, and by type each array or vector
// interface one converts to where the element in its header converts to the entry's element.
var sharedArrays = null;
var registerSharedArrays = (table, count) => {
  const view = createRefreshableDataView(memory);
  const base = asNumber(table);
  const shapes = [0, 1, 2, 3].map(shape => view.getInt32(base + shape * 4, true));
  const targets = new Map();
  for (let index = 0; index < count; index++) {
    const at = base + 16 + index * 12;
    targets.set(view.getInt32(at, true), { shared: view.getInt32(at + 4, true), element: view.getInt32(at + 8, true) });
  }
  sharedArrays = { shapes, targets };
};
var isSharedArrayType = type => type !== 0 && sharedArrays !== null && sharedArrays.shapes.includes(type);
var isAssignable = (object, target) => {
  if (!object) return 0;
  const view = createRefreshableDataView(memory);
  const address = asNumber(object);
  const type = view.getInt32(address, true);
  if (isTypeAssignable(type, target)) return 1;
  const entry = isSharedArrayType(type) ? sharedArrays.targets.get(target) : undefined;
  return entry !== undefined && entry.shared === type
    ? isTypeAssignable(view.getInt32(address + (memory64 ? 24 : 12), true), entry.element)
    : 0;
};
var copyArray = (source, sourceIndex, destination, destinationIndex, length) => {
  const view = createRefreshableDataView(memory);
  const sourceAddress = asNumber(source);
  const destinationAddress = asNumber(destination);
  const dataOffset = memory64 ? 16 : 8;
  const elementTypeOffset = memory64 ? 24 : 12;
  const sourceElement = view.getInt32(sourceAddress + elementTypeOffset, true);
  const destinationElement = view.getInt32(destinationAddress + elementTypeOffset, true);
  const sourceValueSize = valueTypeSizes.get(sourceElement);
  const destinationValueSize = valueTypeSizes.get(destinationElement);
  const sourceIsValue = sourceValueSize !== undefined;
  const destinationIsValue = destinationValueSize !== undefined;
  const sourceType = view.getInt32(sourceAddress, true);
  const destinationType = view.getInt32(destinationAddress, true);
  if (sourceIsValue === destinationIsValue) {
    const [left, right] = isSharedArrayType(sourceType) || isSharedArrayType(destinationType)
      ? [sourceElement, destinationElement]
      : [sourceType, destinationType];
    if (!isTypeAssignable(left, right) &&
        !isTypeAssignable(right, left) &&
        !typeInterfaces.has(sourceElement) &&
        !typeInterfaces.has(destinationElement)) return 1;
  } else if (sourceIsValue) {
    if (!isTypeAssignable(sourceElement, destinationElement)) return 1;
  } else if (!isTypeAssignable(destinationElement, sourceElement)) {
    return 1;
  }
  const sourceData = memory64
    ? view.getBigUint64(sourceAddress + dataOffset, true)
    : view.getUint32(sourceAddress + dataOffset, true);
  const destinationData = memory64
    ? view.getBigUint64(destinationAddress + dataOffset, true)
    : view.getUint32(destinationAddress + dataOffset, true);
  if (sourceIsValue && destinationIsValue) {
    if (sourceValueSize !== destinationValueSize) return 1;
    const byteCount = length * sourceValueSize;
    const sourceStart = asNumber(plus(sourceData, sourceIndex * sourceValueSize));
    const destinationStart = asNumber(
      plus(destinationData, destinationIndex * destinationValueSize));
    const copy = new Uint8Array(memory.buffer, sourceStart, byteCount).slice();
    new Uint8Array(memory.buffer, destinationStart, byteCount).set(copy);
    return 0;
  }
  const referenceSize = memory64 ? 8 : 4;
  const read = address => memory64
    ? view.getBigUint64(address, true)
    : view.getUint32(address, true);
  const write = (address, value) => memory64
    ? view.setBigUint64(address, value, true)
    : view.setUint32(address, value, true);
  if (sourceIsValue) {
    const payloadOffset = valueTypePayloadOffsets.get(sourceElement);
    const objectSize = typeSizes.get(sourceElement);
    for (let offset = 0; offset < length; offset++) {
      const boxed = allocate(objectSize, sourceElement);
      const sourceStart = asNumber(plus(
        sourceData,
        (sourceIndex + offset) * sourceValueSize));
      new Uint8Array(memory.buffer, asNumber(plus(boxed, payloadOffset)), sourceValueSize).set(
        new Uint8Array(memory.buffer, sourceStart, sourceValueSize));
      write(
        asNumber(plus(destinationData, (destinationIndex + offset) * referenceSize)),
        boxed);
    }
    return 0;
  }
  if (destinationIsValue) {
    for (let offset = 0; offset < length; offset++) {
      const boxed = read(asNumber(plus(sourceData, (sourceIndex + offset) * referenceSize)));
      if (!boxed) return 2;
      const boxedType = createRefreshableDataView(memory).getInt32(asNumber(boxed), true);
      if (boxedType !== destinationElement) return 2;
      const payloadOffset = valueTypePayloadOffsets.get(destinationElement);
      const destinationStart = asNumber(plus(
        destinationData,
        (destinationIndex + offset) * destinationValueSize));
      new Uint8Array(memory.buffer, destinationStart, destinationValueSize).set(
        new Uint8Array(
          memory.buffer,
          asNumber(plus(boxed, payloadOffset)),
          destinationValueSize));
    }
    return 0;
  }
  const copyBackward = source === destination &&
    destinationIndex > sourceIndex && destinationIndex < sourceIndex + length;
  for (let step = 0; step < length; step++) {
    const offset = copyBackward ? length - step - 1 : step;
    const value = read(asNumber(plus(
      sourceData,
      (sourceIndex + offset) * referenceSize)));
    if (value && !isAssignable(value, destinationElement)) return 2;
    write(
      asNumber(plus(destinationData, (destinationIndex + offset) * referenceSize)),
      value);
  }
  return 0;
};
var cloneArray = (source, sourceIndex, requestedLength) => {
  const view = createRefreshableDataView(memory);
  const address = asNumber(source);
  const type = view.getInt32(address, true);
  const sourceLength = view.getInt32(address + (memory64 ? 8 : 4), true);
  const fullClone = requestedLength < 0;
  const length = fullClone ? sourceLength : requestedLength;
  if (sourceIndex < 0 || length < 0 || sourceIndex > sourceLength ||
      length > sourceLength - sourceIndex) {
    throw new Error("array clone range out of bounds");
  }
  const element = view.getInt32(address + (memory64 ? 24 : 12), true);
  const valueSize = valueTypeSizes.get(element);
  let clone;
  if (typeSizes.get(type) === (memory64 ? 40 : 24)) {
    if (!fullClone) throw new Error("rectangular array range clone is unsupported");
    const rankFlags = view.getInt32(address + (memory64 ? 28 : 16), true);
    const rank = rankFlags & 0x7fffffff;
    const shape = memory64
      ? view.getBigUint64(address + 32, true)
      : view.getUint32(address + 20, true);
    const dimensions = raw(rank * (rankFlags < 0 ? 8 : 4));
    const output = createRefreshableDataView(memory);
    for (let dimension = 0; dimension < rank; dimension++) {
      output.setInt32(
        asNumber(plus(dimensions, dimension * 4)),
        output.getInt32(asNumber(plus(shape, dimension * 8)), true),
        true);
      if (rankFlags < 0) output.setInt32(asNumber(plus(dimensions, (rank + dimension) * 4)),
        output.getInt32(asNumber(plus(shape, rank * 8 + dimension * 4)), true), true);
    }
    clone = allocateRectangularArray(
      rank,
      dimensions,
      type,
      element,
      valueSize ?? 0,
      valueSize === undefined ? 1 : 0,
      rankFlags < 0);
  } else {
    clone = allocateArray(
      length,
      type,
      element,
      valueSize ?? (memory64 ? 8 : 4));
  }
  if (clone == 0) return clone;
  return copyArray(source, sourceIndex, clone, 0, length) === 0
    ? clone
    : zeroAddress();
};
var clearArray = (array, index, length) => {
  const view = createRefreshableDataView(memory);
  const address = asNumber(array);
  const dataOffset = memory64 ? 16 : 8;
  const elementTypeOffset = memory64 ? 24 : 12;
  const element = view.getInt32(address + elementTypeOffset, true);
  const elementSize = valueTypeSizes.get(element) ?? (memory64 ? 8 : 4);
  const data = memory64
    ? view.getBigUint64(address + dataOffset, true)
    : view.getUint32(address + dataOffset, true);
  new Uint8Array(
    memory.buffer,
    asNumber(plus(data, index * elementSize)),
    length * elementSize).fill(0);
};
var captureStackTrace = exception => {
  if (stackTraceExceptionFieldOffset === null || !exception ||
      stackTraceFrames.length === 0) return;
  var trace = formatStackTrace(stackTraceFrames);
  var traceAddress = allocateText(trace, stackTraceStringTypeId);
  var slot = plus(exception, stackTraceExceptionFieldOffset);
  var view = createRefreshableDataView(memory);
  if (memory64) view.setBigUint64(asNumber(slot), traceAddress, true);
  else view.setUint32(asNumber(slot), traceAddress, true);
};
function nameStackTraceSymbol(methodId, characters, length) {
  var view = createRefreshableDataView(memory);
  var name = "";
  for (var index = 0; index < length; index++) {
    name += String.fromCharCode(view.getUint16(
      asNumber(plus(characters, index * 2)), true));
  }
  stackTraceSymbols.set(methodId, name);
}

var captureStackTraceIfMissing = exception => {
  if (stackTraceExceptionFieldOffset === null || !exception) return;
  var slot = plus(exception, stackTraceExceptionFieldOffset);
  var view = createRefreshableDataView(memory);
  var trace = memory64
    ? view.getBigUint64(asNumber(slot), true)
    : view.getUint32(asNumber(slot), true);
  if (trace === zeroAddress()) captureStackTrace(exception);
};
var dispatchException = exception => {
  lastException = exception;
  var view = createRefreshableDataView(memory);
  for (var frame = exceptionFrames.length; frame > filterSearchFloor; frame--) {
    var active = exceptionFrames[frame - 1];
    active.targetClause = 0;
    var rawCount = active.count >>> 0;
    var filtered = (rawCount >>> 31) !== 0;
    var count = rawCount & 0x7fffffff;
    for (var clause = 0; clause < count; clause++) {
      var accepted = 0;
      if (filtered) {
        var entry = readExceptionClause(
          view,
          active.metadata,
          clause,
          plus,
          asNumber);
        var kind = entry.kind;
        if (kind === 0) {
          accepted = isAssignable(exception, entry.value);
        } else {
          var saved = [lastException, filterSearchFloor, stackTraceFrames.length];
          filterSearchFloor = frame;
          accepted = application.exports["netwasm.filter"](
            entry.value,
            exception,
            active.environment);
          [lastException, filterSearchFloor] = saved;
          stackTraceFrames.length = saved[2];
        }
      } else {
        accepted = isAssignable(
          exception,
          view.getInt32(asNumber(plus(active.metadata, clause * 4)), true));
      }
      if (accepted) {
        active.targetClause = clause + 1;
        return;
      }
    }
  }
};
var beginThrow = exception => {
  captureStackTrace(exception);
  dispatchException(exception);
};
var runtimeValues = {
  memory,
  initialize(staticEnd) {
    if (runtimeInitialized) return 0;
    heap = Math.ceil(Number(staticEnd) / 8) * 8;
    runtimeInitialized = true;
    return 1;
  },
  is_initialized() { return runtimeInitialized ? 1 : 0; },
  allocate,
  // This compiler-only oracle retains its allocations. Collection is explicitly
  // simulated; it must not qualify reclamation, weak clearing, or finalization.
  collect: zero,
  // The write barrier of a collector with generations: this host has no collector to tell.
  record_reference_write() {},
  record_reference_writes() {},
  // The checked mode asks this before each access: this host has no collector to say what is live.
  checked_access() {},
  component_realloc: componentReallocate,
  component_free: zero,
  native_alloc: nativeAlloc,
  native_realloc: nativeRealloc,
  native_free(address) { nativeSizes.delete(address); },
  native_aligned_alloc: nativeAlignedAlloc,
  native_aligned_realloc: nativeAlignedRealloc,
  native_aligned_free(address) { nativeSizes.delete(address); },
  register_types: registerTypes,
  extend_types: registerTypes,
  type_shares_number(table, type, other) {
    const entries = readRuntimeTypeTable(new Uint8Array(memory.buffer), asNumber(table));
    const [one, another] = [type, other].map(id => entries.find(entry => entry.type === id).typeCode);
    return one === another ? 1 : 0;
  },
  type_base_id(type) { return typeBases.get(type) || 0; },
  type_is_assignable: isTypeAssignable,
  register_static_roots: zero,
  root_frame_enter: rootEnter,
  root_frame_leave: zero,
  value_frame_enter: valueEnter,
  // Room for the map words the caller stores after the rounded frame; this
  // runtime never collects, so it has no other use for them.
  value_frame_enter_mapped: (byteCount, words) =>
    valueEnter(((Number(byteCount) + 15) & ~15) + 8 * Number(words)),
  value_frame_leave: zero,
  value_frame_leave_mapped: zero,
  handle_new(target) {
    strongHandles.push(target);
    return strongHandles.length - 1;
  },
  handle_get(handle) { return strongHandles[handle] ?? zeroAddress(); },
  handle_release(handle) { strongHandles[handle] = zeroAddress(); },
  begin_throw: beginThrow,
  begin_rethrow(exception) {
    captureStackTraceIfMissing(exception);
    dispatchException(exception);
  },
  stack_trace_initialize(exceptionFieldOffset, stringTypeId) {
    if (stackTraceExceptionFieldOffset !== null &&
        (stackTraceExceptionFieldOffset !== exceptionFieldOffset ||
          stackTraceStringTypeId !== stringTypeId)) {
      throw new Error("stack trace initialized with conflicting layout");
    }
    stackTraceExceptionFieldOffset = exceptionFieldOffset;
    stackTraceStringTypeId = stringTypeId;
  },
  stack_trace_register_symbol(methodId, characters, length) {
    if (!stackTraceSymbols.has(methodId)) nameStackTraceSymbol(methodId, characters, length);
  },
  stack_trace_rename_symbol: nameStackTraceSymbol,
  stack_trace_frame_enter(methodId) {
    stackTraceFrames.push({ methodId, symbolId: methodId });
  },
  stack_trace_frame_location(methodId, symbolId) {
    var frame = stackTraceFrames.at(-1);
    if (frame?.methodId !== methodId) {
      throw new Error(`stack-trace location has no matching active frame: ${methodId}`);
    }
    frame.symbolId = symbolId;
  },
  stack_trace_frame_leave(methodId) {
    if (stackTraceFrames.at(-1)?.methodId !== methodId) {
      throw new Error(
        `unbalanced stack-trace frame: leave=${stackTraceSymbols.get(methodId) ?? methodId}, ` +
        `frames=${stackTraceFrames.map(frame => stackTraceSymbols.get(frame.symbolId) ?? frame.methodId).join(",")}`);
    }
    stackTraceFrames.pop();
  },
  allocate_reference_array: allocateArray,
  allocate_value_array: allocateArray,
  // The test host's arrays come zeroed; the contract leaves an uninitialized one's elements unspecified.
  allocate_uninitialized_value_array: allocateArray,
  allocate_rectangular_array: allocateRectangularArray,
  allocate_bounded_rectangular_array: (...args) => allocateRectangularArray(...args, true),
  array_rank(array) {
    const view = createRefreshableDataView(memory);
    const address = asNumber(array);
    const type = view.getInt32(address, true);
    if (typeSizes.get(type) !== (memory64 ? 40 : 24)) return 1;
    return view.getInt32(address + (memory64 ? 28 : 16), true) & 0x7fffffff;
  },
  array_get_length(array, dimension) {
    const view = createRefreshableDataView(memory);
    const address = asNumber(array);
    const type = view.getInt32(address, true);
    if (typeSizes.get(type) !== (memory64 ? 40 : 24)) {
      return dimension === 0
        ? view.getInt32(address + (memory64 ? 8 : 4), true)
        : -1;
    }
    const rank = view.getInt32(address + (memory64 ? 28 : 16), true) & 0x7fffffff;
    if (dimension < 0 || dimension >= rank) return -1;
    const shape = memory64
      ? view.getBigInt64(address + 32, true)
      : view.getInt32(address + 20, true);
    return view.getInt32(asNumber(plus(shape, dimension * 8)), true);
  },
  array_get_lower_bound(array, dimension) {
    const view = createRefreshableDataView(memory);
    const address = asNumber(array);
    const type = view.getInt32(address, true);
    if (typeSizes.get(type) !== (memory64 ? 40 : 24)) return 0;
    const rankFlags = view.getInt32(address + (memory64 ? 28 : 16), true);
    if (rankFlags >= 0) return 0;
    const rank = rankFlags & 0x7fffffff;
    const shape = memory64 ? view.getBigInt64(address + 32, true) : view.getInt32(address + 20, true);
    return view.getInt32(asNumber(plus(shape, rank * 8 + dimension * 4)), true);
  },
  array_get_value(array, index, underlying, payloadOffset) {
    const view = createRefreshableDataView(memory);
    const address = asNumber(array);
    const length = view.getInt32(address + (memory64 ? 8 : 4), true);
    if (index < 0 || index >= length) throw new Error("array index out of range");
    const data = memory64
      ? view.getBigUint64(address + 16, true)
      : view.getUint32(address + 8, true);
    let element = view.getInt32(address + (memory64 ? 24 : 12), true);
    let valueSize = valueTypeSizes.get(element);
    if (valueSize === undefined) {
      return memory64
        ? view.getBigUint64(asNumber(plus(data, index * 8)), true)
        : view.getUint32(asNumber(plus(data, index * 4)), true);
    }
    let slot = plus(data, index * valueSize);
    if (underlying) {
      if (!view.getUint8(asNumber(slot))) return memory64 ? 0n : 0;
      slot = plus(slot, asNumber(payloadOffset));
      element = underlying;
      valueSize = valueTypeSizes.get(element);
    }
    const boxed = allocate(typeSizes.get(element), element);
    const payload = valueTypePayloadOffsets.get(element);
    new Uint8Array(memory.buffer, asNumber(plus(boxed, payload)), valueSize).set(
      new Uint8Array(memory.buffer, asNumber(slot), valueSize));
    return boxed;
  },
  array_set_value(array, index, value, underlying, payloadOffset) {
    const view = createRefreshableDataView(memory);
    const address = asNumber(array);
    const element = view.getInt32(address + (memory64 ? 24 : 12), true);
    const data = memory64 ? view.getBigUint64(address + 16, true) : view.getUint32(address + 8, true);
    const size = valueTypeSizes.get(element);
    if (size === undefined) {
      if (value && !isAssignable(value, element)) return 1;
      const slot = asNumber(plus(data, index * (memory64 ? 8 : 4)));
      if (memory64) view.setBigUint64(slot, value, true); else view.setUint32(slot, value, true);
      return 0;
    }
    const slot = asNumber(plus(data, index * size));
    if (!value) { new Uint8Array(memory.buffer, slot, size).fill(0); return 0; }
    const required = underlying || element;
    if (view.getInt32(asNumber(value), true) !== required) return 1;
    const valueSize = valueTypeSizes.get(required);
    if (underlying) {
      new Uint8Array(memory.buffer, slot, size).fill(0);
      view.setUint8(slot, 1);
    }
    new Uint8Array(memory.buffer, slot + asNumber(payloadOffset), valueSize).set(
      new Uint8Array(memory.buffer, asNumber(plus(value, valueTypePayloadOffsets.get(required))), valueSize));
    return 0;
  },
  array_copy: copyArray,
  // The forms a program with shared arrays calls; this host's casts and copies already read their elements.
  array_copy_shared: copyArray,
  array_set_value_shared: (...args) => runtimeValues.array_set_value(...args),
  array_clear: clearArray,
  array_clone: cloneArray,
  allocate_string: allocateString,
  get_type_object: getTypeObject,
  register_type_objects: registerTypeObjects,
  // No Type object cache in memory: compiled GetType asks get_type_object.
  type_object_cache_address: zeroAddress,
  suppress_finalize: zero,
  initialize_finalization: zero,
  allocate_finalizable: tryAllocate,
  allocate_object: tryAllocate,
  // No runs: address zero holds an exhausted run (the first KiB is unused), so
  // every inline allocation takes its slow path.
  allocation_run: zeroAddress,
  allocation_slot: (size) => size,
  allocation_runs_enabled: () => 0,
  allocate_object_fallback: tryAllocate,
  allocate_string_from_run: zeroAddress,
  allocate_string_fallback: (length, type) => allocateString(0, length, type),
  weak_handle_new(target) {
    weakHandles.push(target);
    return weakHandles.length - 1;
  },
  weak_handle_get(handle) { return weakHandles[handle] ?? zeroAddress(); },
  weak_handle_set(handle, target) { weakHandles[handle] = target; },
  weak_handle_release(handle) { weakHandles[handle] = zeroAddress(); },
  ephemeron_handle_new(key, value) {
    ephemeronHandles.push({ key, value });
    return ephemeronHandles.length - 1;
  },
  ephemeron_handle_get_key(handle) {
    return ephemeronHandles[handle]?.key ?? zeroAddress();
  },
  ephemeron_handle_get_value(handle) {
    const entry = ephemeronHandles[handle];
    return entry && entry.key !== zeroAddress() ? entry.value : zeroAddress();
  },
  ephemeron_handle_set_target_to_null(handle) {
    const entry = ephemeronHandles[handle];
    if (entry) {
      entry.key = zeroAddress();
      entry.value = zeroAddress();
    }
  },
  ephemeron_handle_set_value(handle, value) {
    const entry = ephemeronHandles[handle];
    if (entry && entry.key !== zeroAddress()) entry.value = value;
  },
  ephemeron_handle_release(handle) { ephemeronHandles[handle] = null; },
  gc_handle_new(target, kind) {
    gcHandles.push({ target, kind });
    return ((gcHandles.length - 1) << 2) | kind;
  },
  gc_handle_get(handle) { return gcHandles[handle >> 2]?.target ?? zeroAddress(); },
  gc_handle_set(handle, target) {
    const entry = gcHandles[handle >> 2];
    if (entry) entry.target = target;
  },
  gc_handle_release(handle) { gcHandles[handle >> 2] = null; },
  gc_handle_address(handle) {
    // Mirrors object_data_address_resolve: arrays expose their data pointer, strings their
    // characters and other objects the bytes after the type-id header.
    const target = gcHandles[handle >> 2]?.target;
    if (!target) return zeroAddress();
    const view = createRefreshableDataView(memory);
    const type = view.getInt32(asNumber(target), true);
    if (cloneArrayTypes.has(type)) {
      return memory64
        ? view.getBigUint64(asNumber(plus(target, 16)), true)
        : view.getUint32(asNumber(plus(target, 8)), true);
    }
    return plus(target, cloneStringTypes.has(type) ? (memory64 ? 12 : 8) : (memory64 ? 8 : 4));
  },
  object_contains_references(object) {
    var type = createRefreshableDataView(memory).getInt32(asNumber(object), true);
    return (arrayElementReferences.get(type) ?? typeReferences.get(type) === true) ? 1 : 0;
  },
  reregister_for_finalize: zero,
  gc_get_metric() { return 0n; },
  gc_object_generation() { return 0; },
  gc_collect_young: zero,
  // The oracle's collector is the host's: an event loop's idle and quiet collections never collect.
  collect_when_idle() { return 0; },
  collect_when_quiet() { return 0; },
  gc_metric_is_supported(metric) { return metric !== 4; },
  gc_wait_for_pending_finalizers: zero,
  object_identity_hash(value) { return Number(value) | 0; },
  object_clone(source) {
    const view = createRefreshableDataView(memory);
    const type = view.getInt32(asNumber(source), true);
    if (cloneArrayTypes.has(type)) return cloneArray(source, 0, -1);
    if (cloneStringTypes.has(type)) {
      const length = view.getInt32(asNumber(plus(source, memory64 ? 8 : 4)), true);
      const clone = allocateString(0, length, type);
      if (clone == 0) return clone;
      const offset = memory64 ? 12 : 8;
      new Uint8Array(memory.buffer, asNumber(plus(clone, offset)), length * 2).set(
        new Uint8Array(memory.buffer, asNumber(plus(source, offset)), length * 2));
      return clone;
    }
    const size = typeSizes.get(type);
    const clone = allocate(size, type);
    new Uint8Array(memory.buffer, asNumber(clone), size).set(
      new Uint8Array(memory.buffer, asNumber(source), size));
    return clone;
  },
  boxed_value_clone(source) {
    const view = createRefreshableDataView(memory);
    const type = view.getInt32(asNumber(source), true);
    const objectSize = typeSizes.get(type);
    const valueSize = valueTypeSizes.get(type);
    const payloadOffset = valueTypePayloadOffsets.get(type);
    if (objectSize === undefined || valueSize === undefined || payloadOffset === undefined) {
      throw new Error("boxed value layout is missing");
    }
    const clone = allocate(objectSize, type);
    new Uint8Array(memory.buffer, asNumber(plus(clone, payloadOffset)), valueSize).set(
      new Uint8Array(memory.buffer, asNumber(plus(source, payloadOffset)), valueSize));
    return clone;
  },
  runtime_helpers_equals(left, right) {
    if (left === right) return 1;
    if (left === zeroAddress() || right === zeroAddress()) return 0;
    const view = createRefreshableDataView(memory);
    const leftType = view.getInt32(asNumber(left), true);
    const rightType = view.getInt32(asNumber(right), true);
    if (leftType !== rightType) return 0;
    const valueSize = valueTypeSizes.get(leftType);
    const payloadOffset = valueTypePayloadOffsets.get(leftType);
    if (valueSize === undefined || payloadOffset === undefined) return 0;
    const leftBytes = new Uint8Array(
      memory.buffer, asNumber(plus(left, payloadOffset)), valueSize);
    const rightBytes = new Uint8Array(
      memory.buffer, asNumber(plus(right, payloadOffset)), valueSize);
    return leftBytes.every((value, index) => value === rightBytes[index]) ? 1 : 0;
  },
  random_seed() {
    runtimeRandomState = BigInt.asUintN(
      64,
      runtimeRandomState + 0x9e3779b97f4a7c15n);
    return runtimeRandomState;
  },
  report_unobserved_task_exception: zero,
  report_unhandled_exception: zero,
  // The runtime writes the stop's line (runtime_environment_contract.mjs checks its text); the oracle writes a stand-in
  // to the host's standard error, where a test reads that the program reported the stop before its trap.
  report_dispatch_miss() { process.stderr.write("dispatch miss report\n"); },
  is_assignable: isAssignable,
  register_shared_arrays: registerSharedArrays,
  is_assignable_shared: isAssignable,
  startup_snapshot_begin: zero,
  startup_snapshot_resume: zero,
  startup_snapshot_waiting: zero,
  end_catch() { lastException = 0; },
  exception_frame_enter(metadata, count) {
    exceptionFrames.push({
      metadata,
      count,
      environment: 0,
      targetClause: 0,
      stackTraceDepth: stackTraceFrames.length,
    });
    return exceptionFrames.length;
  },
  exception_frame_set_environment(token, environment) {
    exceptionFrames[token - 1].environment = environment;
  },
  exception_frame_leave(token) {
    if (token !== exceptionFrames.length) throw new Error("unbalanced EH frame");
    departedExceptionFrame = exceptionFrames.pop();
  },
  // Methods leave their frames only on normal exit, so a landing pad drops the
  // stack-trace frames the exception left behind.
  exception_frame_unwind(token) {
    if (token !== exceptionFrames.length) throw new Error("unbalanced EH frame");
    var frame = exceptionFrames[token - 1];
    if (frame.stackTraceDepth > stackTraceFrames.length) {
      throw new Error("an exception frame outlived its stack-trace frames");
    }
    stackTraceFrames.length = frame.stackTraceDepth;
    departedExceptionFrame = exceptionFrames.pop();
  },
  // A catch without filters registers its frame only while a frame with filters is registered; otherwise its landing
  // pad selects its own clause.
  exception_filter_frames_live() {
    return exceptionFrames.some(frame => ((frame.count >>> 0) >>> 31) !== 0) ? 1 : 0;
  },
  exception_catch_select(exception, metadata, count) {
    var view = createRefreshableDataView(memory);
    for (var clause = 0; clause < count; clause++) {
      if (isAssignable(exception, view.getInt32(asNumber(plus(metadata, clause * 4)), true))) return clause + 1;
    }
    return 0;
  },
  exception_frame_target_clause(token) {
    if (token !== exceptionFrames.length + 1) throw new Error("unbalanced EH query");
    return departedExceptionFrame.targetClause;
  },
  // A landing pad returns the arenas to where its method stood as the block began (frames_unwind), from marks read after
  // the prologue or as the block begins where the method's own frames do not say: only the stack-trace depth matters
  // here, since this runtime never collects.
  frame_mark_root: zeroAddress,
  frame_mark_value_cursor: zeroAddress,
  frame_mark_stack_trace() { return stackTraceFrames.length; },
  // A landing pad's one-slot root frame for the exception in flight, holding it.
  exception_cell_enter(exception) {
    var cell = rootEnter(1);
    writeAddress(createRefreshableDataView(memory), cell, 0, exception);
    return cell;
  },
  exception_cell_leave: zero,
  frame_marks_rewind(root, valueCursor, stackTraceDepth) {
    unwindStackTrace(stackTraceDepth);
  },
  frames_unwind(root, valueFrame, valueFrameSize, stackTraceDepth) {
    unwindStackTrace(stackTraceDepth);
  },
  finalizer_safepoint: zeroAddress,
  finalizers_waiting: zero,
};
// CoreLib's Math and MathF import the C library's math functions (libc, which every program links).
Object.assign(runtimeValues, await loadOracleLibm(new URL(".", import.meta.url), target, () => memory));
// The C library's text for an errno value, of the oracle's own: NativeLastErrorIntegration compares the real texts.
var errorTexts = new Map();
runtimeValues.strerror = number => {
  if (!errorTexts.has(number)) {
    var text = new TextEncoder().encode(`Oracle error ${number}\0`);
    var pointer = raw(text.length);
    new Uint8Array(memory.buffer, asNumber(pointer), text.length).set(text);
    errorTexts.set(number, pointer);
  }
  return errorTexts.get(number);
};
// NetWasm.App.Runtime's cryptography shim (libSystem.Security.Cryptography.Native.OpenSsl) is not linked here, nor are the
// address getters of the callbacks and the trampolines of calls through a function pointer, which a native link would
// provide.
var runtime = createDeclaredOracleImports("netwasm.runtime.v1", runtimeValues,
  name => name.startsWith("CryptoNative_") || name.startsWith("NetWasmCryptoNative_") ||
    name.startsWith("__netwasm_callback_address_") || name.startsWith("netwasm_calli_"));
// Code splitting (docs/code-splitting.md): the oracle links the pieces the configuration names into the application
// before its entry runs, or, with splitPiecesLinked false, links none while still answering that each is loaded, so a
// stand-in finds its slot empty. LazyModule's host imports answer through the interop status ABI: success, with the
// scalar result at the descriptor's address. A piece is never fetched here. split_not_loaded reports the piece the
// build numbered, by its name from the configuration, on standard error and returns, as the browser's loader does; the
// stand-in's trap then ends the run. The string and error imports that JSImport brings are never called.
var splitPieces = Array.isArray(hostConfiguration.splitPieces) ? hostConfiguration.splitPieces : null;
var splitPieceNames = Array.isArray(hostConfiguration.splitPieceNames) ? hostConfiguration.splitPieceNames : [];
var splitHostValues = splitPieces === null ? {} : {
  split_is_loaded(_piece, descriptor) {
    createRefreshableDataView(memory).setInt32(asNumber(descriptor), 1, true);
    return 0;
  },
  split_load() { throw new Error("the oracle links lazily loaded pieces before the entry runs"); },
  split_not_loaded(number) {
    var name = splitPieceNames[number] ?? `#${String(number)}`;
    process.stderr.write(`Code from lazily loaded piece '${name}' ran before the piece was loaded, so the program stops.\n`);
    return 0;
  },
  interop_string_length() { throw new Error("the oracle passes no JavaScript strings"); },
  interop_copy_string_utf16() { throw new Error("the oracle passes no JavaScript strings"); },
  interop_release_handle() { throw new Error("the oracle passes no JavaScript strings"); },
  value_release() { throw new Error("the oracle holds no JavaScript handles"); },
  value_copy() { throw new Error("the oracle holds no JavaScript handles"); },
  error_pending_managed() { throw new Error("the oracle's host imports do not fail"); },
  error_pending_message() { throw new Error("the oracle's host imports do not fail"); },
  error_take() { throw new Error("the oracle's host imports do not fail"); },
  error_same() { throw new Error("the oracle's host imports do not fail"); },
  error_stack() { throw new Error("the oracle's host imports do not fail"); },
  error_offer_export() { throw new Error("the oracle's host imports do not fail"); },
};
var compiledSplitPieces = splitPieces === null || hostConfiguration.splitPiecesLinked === false
  ? []
  : await Promise.all(splitPieces.map(async path => WebAssembly.compile(await readFile(path))));
var hotReloadPatches = await Promise.all(
  (hostConfiguration.hotReloadPatches ?? []).map(async path => WebAssembly.compile(await readFile(path))));
var host = createDeclaredOracleImports("netwasm.host.v1", {
  ...splitHostValues,
  write_i32: zero,
  // An exported method called as the entry: nobody waits for its task here, and an exception that leaves it ends the run.
  task_completed() {},
  capture_managed_exception_v1() { throw new Error("an exception left a method the oracle called"); },
  // A raw module takes its symbols files from its host (host-symbol-files.mjs).
  symbols_read(kind, address) {
    var suffix = kind === 1 ? ".type-symbols" : ".method-symbols";
    var file = sidecarFiles.get(suffix);
    if (file === undefined) return -1;
    var start = asNumber(address) >>> 0;
    if (start === 0) sidecarOpens.push(suffix);
    else new Uint8Array(memory.buffer, start, file.length).set(file);
    return file.length;
  },
  // What a host that takes output has instead of wasi:cli's streams (host-output.mjs).
  output_write(stream, address, length) {
    (stream === 1 ? capturedStdout : capturedStderr).push(new Uint8Array(memory.buffer, asNumber(address), length).slice());
  },
  // Report through the oracle observation, not an ignored host callback.
  raise_terminal_exception() {},
  report_terminal_exception_v2(
    typeId,
    _messageReference,
    _messageLength,
    stackTraceReference,
    stackTraceLength) {
    terminalExceptionTypeId = typeId;
    terminalExceptionStackTrace = readManagedTextPayload(
      stackTraceReference,
      stackTraceLength);
  },
});

try {
  var bytes = await readFile(modulePath);
  var compiledModule = await WebAssembly.compile(bytes);
  var observations = [];
  for (var inputIndex = 0; inputIndex < inputs.length; inputIndex++) {
        var inputDescriptor = inputs[inputIndex];
        var input = inputDescriptor !== null
            && typeof inputDescriptor === "object"
            && typeof inputDescriptor.i64 === "string"
            ? BigInt(inputDescriptor.i64)
            : inputDescriptor;
    resetRuntimeState();
    currentInput = input;
    try {
      var canonicalPrefix = memory64 ? "cm64p2" : "cm32p2";
      application = await WebAssembly.instantiate(compiledModule, addUnprovidedWasiImports(
        WebAssembly.Module.imports(compiledModule), {
        "netwasm.runtime.v1": runtime,
        "netwasm.host.v1": host,
        "$root": componentBuiltIns,
        [`${canonicalPrefix}|wasi:cli/environment@0.3`]: wasiEnvironment,
        [`${canonicalPrefix}|wasi:cli/exit@0.3`]: wasiExit,
        [`${canonicalPrefix}|wasi:cli/stderr@0.3`]: wasiStderr,
        "wasi:cli/stderr@0.3.2": wasiStderrBuiltIns,
        [`${canonicalPrefix}|wasi:filesystem/preopens@0.3`]: wasiPreopens,
        [`${canonicalPrefix}|wasi:filesystem/types@0.3`]: wasiFilesystem,
        "wasi:filesystem/types@0.3.2": wasiFilesystemBuiltIns,
        [`${canonicalPrefix}|wasi:clocks/system-clock@0.3`]: wasiSystemClock,
        [`${canonicalPrefix}|wasi:clocks/monotonic-clock@0.3`]: wasiMonotonicClock,
        "wasi:clocks/monotonic-clock@0.3.2": wasiMonotonicClockBuiltIns,
        [`${canonicalPrefix}|wasi:random/random@0.3`]: wasiRandom,
        ...createStandardStreamOracleImports(),
        ...createSocketOracleImports(),
        ...createCallOracleImports(),
        }, "the oracle"));
      for (var compiledPiece of compiledSplitPieces) {
        var splitMain = {};
        for (var splitExport of WebAssembly.Module.imports(compiledPiece)) {
          splitMain[splitExport.name] = application.exports["netwasm.split." + splitExport.name];
        }
        await WebAssembly.instantiate(compiledPiece, { "netwasm.split.main": splitMain });
      }
      var initialize = application.exports[
        memory64 ? "cm64p2_initialize" : "cm32p2_initialize"];
      hostPhase = "initialization";
      // The build runs a snapshot's setup; an unlinked module runs it here.
      application.exports[canonicalPrefix + "_startup_snapshot"]?.();
      if (typeof initialize === "function") initialize();
      hostPhase = "entry";
      var value;
      for (var invocationIndex = 0;
           invocationIndex < entryInvocationCount;
           invocationIndex++) {
        value = application.exports[entryExportName](input);
      }
      // Hot reload: each patch goes into the running instance, whose entry then runs again. The observation holds every
      // run's value.
      if (hotReloadPatches.length !== 0) {
        var values = [value];
        for (var patch of hotReloadPatches) {
          hostPhase = "patch";
          await WebAssembly.instantiate(patch, { "netwasm.hotreload": application.exports });
          hostPhase = "entry";
          values.push(application.exports[entryExportName](input));
        }
        value = values.join(",");
      }
      if (callbackEntry) {
        var callback = application.exports["netwasm.entry.callback"];
        var exitCode = application.exports["netwasm.entry.exit_code"];
        if (typeof callback !== "function" || typeof exitCode !== "function") {
          throw new Error("the callback-lifted entry's exports are missing");
        }
        var code = value;
        while ((code & 15) === callbackWait) {
          hostPhase = "callback";
          code = callback(subtaskEvent, takeDueWait(), subtaskReturned);
        }
        if (code !== callbackExit) {
          throw new Error(`the callback-lifted entry returned callback code ${code}`);
        }
        hostPhase = "exit";
        value = exitCode();
      }
      hostPhase = "completed";
      observations.push(createValue(value));
    } catch (error) {
      if (error instanceof ProcessExit) {
        hostPhase = "exit";
        observations.push(createValue(callbackEntry ? entryResult(error.code) : error.code));
      } else {
        // A trap's stack names the functions it stopped in.
        if (error instanceof WebAssembly.RuntimeError) process.stderr.write(`${error.stack}\n`);
        observations.push(createException(error));
      }
    }
    process.stderr.write(`NETWASM_PROGRESS ${inputIndex + 1}/${inputs.length}\n`);
  }
  emit(batched ? observations : observations[0]);
} catch (error) {
  var observation = createException(error);
  emit(batched ? inputs.map(() => observation) : observation);
}

// The oracle's network only creates and drops TCP sockets (as a client does before it observes a
// cancelled connect), and its file system holds only the time zone asset. What else of wasi:sockets,
// wasi:tls or wasi:filesystem a program links, addUnprovidedWasiImports gives it.
function createSocketOracleImports() {
  var prefix = memory64 ? "cm64p2" : "cm32p2";
  return {
    [`${prefix}|wasi:sockets/types@0.3`]: {
      // result<tcp-socket, error-code>: error-code's other case holds an option<string>, so the
      // payload is pointer-aligned.
      "[static]tcp-socket.create"(family, result) {
        var view = createRefreshableDataView(memory);
        view.setUint8(asNumber(result), 0);
        var handle = newComponentHandle({ kind: "tcp-socket", family });
        view.setInt32(asNumber(plus(result, memory64 ? 8 : 4)), handle, true);
      },
      "tcp-socket_drop"(handle) {
        if (componentHandles.get(handle)?.kind !== "tcp-socket") {
          throw new TypeError(`Unknown tcp-socket: ${handle}`);
        }
        componentHandles.delete(handle);
      },
    },
  };
}

// test:calls/host, whose calls never return: `refuse` never takes its arguments and `accept` takes them. `dropped` counts
// the handles the program drops.
function createCallOracleImports() {
  var dropped = 0;
  var drop = handle => {
    componentHandles.delete(handle);
    dropped++;
  };
  var ends = kind => () => {
    var readable = newComponentHandle({ kind });
    return BigInt(newComponentHandle({ kind }) >>> 0) << 32n | BigInt(readable >>> 0);
  };
  // Neither call reads a stream or future it is sent.
  var copy = () => copyDropped;
  var prefix = memory64 ? "cm64p2" : "cm32p2";
  return {
    [`${prefix}|test:calls/host@1`]: {
      "[constructor]item": () => newComponentHandle({ kind: "item" }),
      item_drop: drop,
      dropped: () => dropped,
    },
    "test:calls/host@1.0.0": {
      "[async-lower]refuse": () => newComponentHandle({ kind: "subtask", neverStarted: true }) * 16,
      "[async-lower]accept": () => newComponentHandle({ kind: "subtask" }) * 16 + subtaskStarted,
      "[stream-new-0]refuse": ends("stream"),
      "[async-lower][stream-read-0]refuse": copy,
      "[async-lower][stream-write-0]refuse": copy,
      "[stream-cancel-read-0]refuse": copy,
      "[stream-drop-readable-0]refuse": drop,
      "[stream-drop-writable-0]refuse": handle => { componentHandles.delete(handle); },
      "[future-new-1]refuse": ends("future"),
      "[async-lower][future-read-1]refuse": copy,
      "[async-lower][future-write-1]refuse": copy,
      "[future-drop-readable-1]refuse": drop,
      "[future-drop-writable-1]refuse": handle => { componentHandles.delete(handle); },
    },
  };
}

// wasi:cli's standard streams. stdout and stderr are captured into the observation, standard
// input is empty and no stream is a terminal. Like every other operation here, a copy completes
// at once. write-via-stream receives the readable end of a stream the guest created; the guest
// writes into the writable end, so the oracle routes each pair's bytes to the sink its readable
// end was handed to. Each future<result<_, error-code>> resolves to ok.
function createStandardStreamOracleImports() {
  var prefix = memory64 ? "cm64p2" : "cm32p2";
  var take = (handle, kind) => {
    var value = componentHandles.get(handle);
    if (value?.kind !== kind) throw new TypeError(`Unknown ${kind}: ${handle}`);
    return value;
  };
  var drop = (handle, kind) => {
    take(handle, kind);
    componentHandles.delete(handle);
  };
  var readOk = (future, result) => {
    take(future, "future");
    createRefreshableDataView(memory).setUint8(asNumber(result), 0);
    return copyCompleted;
  };
  var output = (name, sink) => ({
    [`${prefix}|wasi:cli/${name}@0.3`]: {
      "write-via-stream"(readable) {
        take(readable, "stream-readable").pair.sink = sink;
        componentHandles.delete(readable);
        return newComponentHandle({ kind: "future" });
      },
    },
    [`wasi:cli/${name}@0.3.2`]: {
      "[stream-new-0]write-via-stream"() {
        var pair = { sink: null };
        var readable = newComponentHandle({ kind: "stream-readable", pair });
        var writable = newComponentHandle({ kind: "stream-writable", pair });
        return (BigInt(writable) << 32n) | BigInt(readable);
      },
      "[async-lower][stream-write-0]write-via-stream"(writable, buffer, length) {
        var { pair } = take(writable, "stream-writable");
        if (pair.sink === null) throw new Error(`${name} was written before write-via-stream`);
        var count = asNumber(length);
        pair.sink.push(new Uint8Array(memory.buffer, asNumber(buffer), count).slice());
        return count * 16 + copyCompleted;
      },
      "[stream-drop-writable-0]write-via-stream": writable => drop(writable, "stream-writable"),
      "[async-lower][future-read-1]write-via-stream": readOk,
      "[future-drop-readable-1]write-via-stream": future => drop(future, "future"),
    },
  });
  var noTerminal = result => createRefreshableDataView(memory).setUint8(asNumber(result), 0);
  return {
    ...output("stdout", capturedStdout),
    ...output("stderr", capturedStderr),
    [`${prefix}|wasi:cli/stdin@0.3`]: {
      "read-via-stream"(result) {
        var view = createRefreshableDataView(memory);
        view.setInt32(asNumber(result), newComponentHandle({ kind: "stream-readable" }), true);
        view.setInt32(asNumber(plus(result, 4)), newComponentHandle({ kind: "future" }), true);
      },
    },
    "wasi:cli/stdin@0.3.2": {
      "[async-lower][stream-read-0]read-via-stream"(readable) {
        take(readable, "stream-readable");
        return copyDropped;
      },
      "[stream-drop-readable-0]read-via-stream": readable => drop(readable, "stream-readable"),
      "[async-lower][future-read-1]read-via-stream": readOk,
      "[future-drop-readable-1]read-via-stream": future => drop(future, "future"),
    },
    [`${prefix}|wasi:cli/terminal-stdin@0.3`]: { "get-terminal-stdin": noTerminal },
    [`${prefix}|wasi:cli/terminal-stdout@0.3`]: { "get-terminal-stdout": noTerminal },
    [`${prefix}|wasi:cli/terminal-stderr@0.3`]: { "get-terminal-stderr": noTerminal },
    [`${prefix}|wasi:cli/terminal-input@0.3`]: {
      "terminal-input_drop"() { throw new Error("the oracle has no terminal"); },
    },
    [`${prefix}|wasi:cli/terminal-output@0.3`]: {
      "terminal-output_drop"() { throw new Error("the oracle has no terminal"); },
    },
  };
}

function decodeCapturedOutput(chunks) {
  return Buffer.concat(chunks.map(chunk => Buffer.from(chunk))).toString("utf8");
}

function resetRuntimeState() {
  memory = createTargetMemory();
  runtimeValues.memory = memory;
  heap = 16;
  runtimeInitialized = false;
  lastException = 0;
  terminalExceptionTypeId = null;
  terminalExceptionStackTrace = null;
  departedExceptionFrame = null;
  filterSearchFloor = 0;
  typeBases = new Map();
  typeSizes = new Map();
  typeAssignable = new Map();
  typeInterfaces = new Set();
  valueTypeSizes = new Map();
  valueTypePayloadOffsets = new Map();
  typeReferences = new Map();
  valueTypeReferences = new Map();
  arrayElementReferences = new Map();
  typeObjects = new Map();
  exceptionFrames = [];
  stackTraceFrames = [];
  stackTraceSymbols = new Map(hostMethodSymbols);
  stackTraceExceptionFieldOffset = null;
  stackTraceStringTypeId = 0;
  weakHandles = [zeroAddress()];
  ephemeronHandles = [null];
  strongHandles = [zeroAddress()];
  gcHandles = [null];
  descriptors = new Map();
  nextDescriptor = 2;
  application = undefined;
  wasiEnvironmentReads = 0;
  wasiPreopenReads = 0;
  wasiEnvironmentResult = null;
  wasiEnvironmentLength = null;
  randomByte = 0;
  wasiOpenCalls = 0;
  wasiReadCalls = 0;
  pendingWaits = [];
  hostPhase = "initialization";
}

function readTrace() {
  return typeof application?.exports.trace === "function"
    ? application.exports.trace()
    : 0;
}

function readTraceRecords() {
  if (typeof application?.exports.trace_count !== "function") return [];
  var records = [];
  var count = application.exports.trace_count();
  for (var index = 0; index < count; index++) {
    records.push({
      kind: application.exports.trace_kind(index),
      eventId: application.exports.trace_event_id(index),
      payloadLow: application.exports.trace_payload_low(index),
      payloadHigh: application.exports.trace_payload_high(index),
    });
  }
  return records;
}

// The process exits with the low eight bits of an asynchronous Main's result, which the entry
// still holds; the oracle observes the whole result when the exit carried it, and otherwise the
// code of an exit the program asked for itself.
function entryResult(code) {
  var result = application.exports["netwasm.entry.exit_code"]();
  return (result & 255) === code ? result : code;
}

function createValue(value) {
  return {
    kind: "value",
    value: typeof value === "bigint" ? { i64: value.toString() } : value,
    exceptionTypeId: null,
    trace: readTrace(),
    traceRecords: readTraceRecords(),
    wasiEnvironmentReads,
    wasiPreopenReads,
    wasiEnvironmentResult,
    wasiEnvironmentLength,
    stdout: decodeCapturedOutput(capturedStdout),
    stderr: decodeCapturedOutput(capturedStderr),
    sidecarOpens,
    standardError,
  };
}

function createException(error) {
  var exceptionTypeId = terminalExceptionTypeId ?? (lastException
    ? createRefreshableDataView(memory).getInt32(asNumber(lastException), true)
    : null);
  return {
    kind: exceptionTypeId !== null ? "exception" : "trap",
    value: null,
    exceptionTypeId,
    trace: readTrace(),
    traceRecords: readTraceRecords(),
    detail: (error instanceof Error ? `${error.name}: ${error.message}` : String(error)) +
      `; hostPhase=${hostPhase}`,
    wasiEnvironmentReads,
    wasiPreopenReads,
    wasiOpenCalls,
    wasiReadCalls,
    managedMessage: readManagedExceptionMessage(),
    managedStackTrace: terminalExceptionStackTrace ??
      readManagedExceptionStackTrace() ?? readActiveStackTrace(),
  };
}

function readActiveStackTrace() {
  return stackTraceFrames.length === 0 ? null : formatStackTrace(stackTraceFrames);
}

function formatStackTrace(frames) {
  return frames.slice().reverse().map(frame =>
    `at ${stackTraceSymbols.get(frame.symbolId) ?? `method#${frame.symbolId}`}`).join("\n");
}

function readManagedExceptionMessage() {
  if (!lastException) return null;
  var view = createRefreshableDataView(memory);
  var fieldOffset = memory64 ? 8 : 4;
  var message = memory64
    ? view.getBigInt64(asNumber(lastException) + fieldOffset, true)
    : view.getInt32(asNumber(lastException) + fieldOffset, true);
  return readManagedText(message);
}

function readManagedExceptionStackTrace() {
  if (!lastException || stackTraceExceptionFieldOffset === null) return null;
  var view = createRefreshableDataView(memory);
  var trace = memory64
    ? view.getBigInt64(
      asNumber(lastException) + stackTraceExceptionFieldOffset,
      true)
    : view.getInt32(
      asNumber(lastException) + stackTraceExceptionFieldOffset,
      true);
  return readManagedText(trace);
}

function readManagedText(text) {
  if (!text) return null;
  var view = createRefreshableDataView(memory);
  var fieldOffset = memory64 ? 8 : 4;
  var length = view.getInt32(asNumber(text) + fieldOffset, true);
  if (length < 0 || length > 4096) return null;
  var characters = new Array(length);
  var characterAddress = asNumber(text) + fieldOffset + 4;
  for (var index = 0; index < length; index++) {
    characters[index] = view.getUint16(characterAddress + index * 2, true);
  }
  return String.fromCharCode(...characters);
}

function readManagedTextPayload(text, length) {
  if (!text) return Number(length) === 0 ? null : "<stack trace unavailable>";
  var count = Number(length);
  if (!Number.isSafeInteger(count) || count < 0) return "<stack trace unavailable>";
  var dataOffset = memory64 ? 12 : 8;
  var units = new Uint16Array(memory.buffer, asNumber(text) + dataOffset, count);
  var value = "";
  for (var unit of units) value += String.fromCharCode(unit);
  return value;
}

function emit(observation) {
  process.stdout.write(JSON.stringify(observation));
}
