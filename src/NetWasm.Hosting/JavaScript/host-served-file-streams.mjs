// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The contents and entries of the app's own files. The app gets what C# wrote when C# ends the write, all at once, so that
// it can answer C# that cannot wait.

import { readByteChunk } from "./byte-chunk.mjs";
import { list } from "./host-served-checks.mjs";
import { fileOutcomes } from "./host-served-file-outcomes.mjs";
import { fileTypeSize, writeFileType, writeOutcome } from "./host-wasi-file-types.mjs";

const completed = 0;

const bytes = {
  read(value) {
    const chunk = readByteChunk(value);
    return chunk.length === 0 ? undefined : chunk;
  },
  write(canonical, address, length, chunk) {
    const taken = chunk.subarray(0, length);
    canonical.bytes(address, taken.length).set(taken);
    return { count: taken.length, rest: taken.length === chunk.length ? undefined : chunk.subarray(taken.length) };
  },
};

const entries = {
  read: entry => entry,
  write(canonical, address, length, entry) {
    if (length === 0) return { count: 0, rest: entry };
    const { type, name } = entry;
    writeFileType(canonical, address, type);
    canonical.writeString(address + fileTypeSize(canonical.pointerSize), name);
    return { count: 1, rest: undefined };
  },
};

const start = (files, result, descriptor, method, given, items) => files.serve(method, () => {
  const { canonical, handles, streams } = files;
  const [source, outcome] = list(files.ask(handles.get(descriptor), method, given, failure => [[], failure]));
  const address = canonical.toNumber(result);
  const view = canonical.view();
  view.setInt32(address, streams.give(`wasi:filesystem/types ${method}`, source, items), true);
  const ending = streams.openResult(`wasi:filesystem/types ${method}`, fileOutcomes.check, fileOutcomes.thrown);
  view.setInt32(address + 4, ending.handle, true);
  ending.settle(outcome);
});

export const readFile = files => (descriptor, offset, result) =>
  start(files, result, descriptor, "readViaStream", [BigInt.asUintN(64, offset)], bytes);

export const readDirectory = files => (descriptor, result) => start(files, result, descriptor, "readDirectory", [], entries);

const read = method => ({ serve, streams }) => (...given) => serve(method, () => streams.read(...given));

export const readFileStream = /* @__PURE__ */ read("readViaStream");
export const readDirectoryStream = /* @__PURE__ */ read("readDirectory");

export const dropReadStream = ({ serve, streams }) => stream => serve("readViaStream", () => streams.endRead(stream));

export const readOutcome = ({ canonical, streams }) => (future, result) => streams.readResult(future,
  outcome => writeOutcome(canonical, canonical.toNumber(result), outcome, canonical.pointerSize));

export const cancelReadStream = ({ streams }) => stream => streams.cancelRead(stream);

export const cancelOutcome = ({ streams }) => future => streams.cancelResult(future);

export const dropOutcome = ({ streams }) => future => streams.endResult(future);

// What C# wrote, for `for` and `for await`.
const written = chunks => ({
  [Symbol.iterator]: () => chunks[Symbol.iterator](),
  async *[Symbol.asyncIterator]() { yield* chunks; },
});

// One number for both ends, which the program only passes back.
export const createWriteStream = ({ waitables }) => () => {
  const stream = BigInt(waitables.add({ chunks: [], finish() {}, abandon() {} }));
  return stream << 32n | stream;
};

export const writeFile = ({ ask, handles, streams, waitables }) => (descriptor, stream, offset) => {
  const file = handles.get(descriptor);
  const writing = waitables.find(stream);
  const ending = streams.openResult("wasi:filesystem/types writeViaStream", fileOutcomes.check, fileOutcomes.thrown);
  writing.finish = () => ending.settle(
    ask(file, "writeViaStream", [written(writing.chunks), BigInt.asUintN(64, offset)], failure => failure));
  return ending.handle;
};

export const writeFileStream = ({ canonical, waitables }) => (stream, address, length) => {
  const count = canonical.toNumber(length);
  waitables.find(stream).chunks.push(canonical.bytes(canonical.toNumber(address), count).slice());
  return (count << 4) | completed;
};

export const endWriteStream = ({ serve, waitables }) => stream => {
  const writing = waitables.find(stream);
  waitables.remove(writing);
  serve("writeViaStream", writing.finish);
};
