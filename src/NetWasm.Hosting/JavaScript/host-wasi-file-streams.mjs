// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The functions of wasi:filesystem that read and write files and list directories, for createFileSystem's files. The
// program reads and writes through streams, and a future tells how each went. Each generated line calls the one it needs.

import { fileTypeSize, writeFileType, writeOutcome } from "./host-wasi-file-types.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";
import { readSyncFuture, syncDrainKey } from "./sync-values.mjs";

const completed = 0;
const dropped = 1;

// Gives the program the two ends of a read: its stream, and the future of how it went.
const start = ({ canonical, handles }, result, [stream, future]) => {
  const address = canonical.toNumber(result);
  const view = canonical.view();
  view.setInt32(address, handles.acquire({ items: stream[Symbol.iterator](), rest: undefined }), true);
  view.setInt32(address + 4, handles.acquire(readSyncFuture(future)), true);
};

export const readFile = files => (descriptor, offset, result) =>
  start(files, result, files.handles.get(descriptor).readViaStream(offset));

export const readDirectory = files => (descriptor, result) =>
  start(files, result, files.handles.get(descriptor).readDirectory());

// A chunk of the file may be longer than the program's buffer, so its rest waits for the next read.
export const readFileStream = ({ canonical, handles }) => (stream, address, length) => {
  const reading = handles.get(stream);
  const chunk = reading.rest ?? reading.items.next().value;
  if (chunk === undefined) return dropped;
  const taken = chunk.subarray(0, canonical.toNumber(length));
  canonical.bytes(canonical.toNumber(address), taken.length).set(taken);
  reading.rest = taken.length === chunk.length ? undefined : chunk.subarray(taken.length);
  return (taken.length << 4) | completed;
};

export const readDirectoryStream = ({ canonical, handles }) => (stream, address, length) => {
  const { items } = handles.get(stream);
  const nameOffset = fileTypeSize(canonical.pointerSize);
  const size = nameOffset + canonical.pointerSize * 2;
  const capacity = canonical.toNumber(length);
  let target = canonical.toNumber(address);
  let count = 0;
  for (; count < capacity; count++) {
    const { done, value: entry } = items.next();
    if (done) break;
    writeFileType(canonical, target, entry.type);
    canonical.writeString(target + nameOffset, entry.name);
    target += size;
  }
  return count === 0 ? dropped : (count << 4) | completed;
};

// Ends a read the program did not finish, which closes its file.
export const dropReadStream = ({ handles }) => stream => {
  handles.get(stream).items.return?.();
  handles.release(stream);
};

export const readOutcome = ({ canonical, handles }) => (future, result) => {
  writeOutcome(canonical, canonical.toNumber(result), handles.get(future)(), canonical.pointerSize);
  return completed;
};

// The files answer at once, so no operation can be cancelled.
const nothingPending = () => () => { throw new WebAssembly.RuntimeError("no file operation is pending"); };

export const cancelReadStream = nothingPending;
export const cancelOutcome = nothingPending;

export const dropOutcome = ({ handles }) => future => handles.release(future);

// Both ends of a new stream are one number, since the host takes the program's bytes without a reader of its own.
export const createWriteStream = ({ handles }) => () => {
  const stream = BigInt(handles.acquire({ chunks: [], ended: false }));
  return stream << 32n | stream;
};

// The file gets the bytes when the program asks how the write went, which it does after it ended the stream.
export const writeFile = ({ handles }) => (descriptor, stream, offset) => {
  const writing = handles.get(stream);
  const drain = () => writing.chunks.shift() ?? null;
  const readWritten = readSyncFuture(handles.get(descriptor).writeViaStream({ [syncDrainKey]: drain }, offset));
  return handles.acquire(() => {
    if (!writing.ended) throw new NetWasmHostError("the program asked how a file write went before it ended the write");
    return readWritten();
  });
};

export const writeFileStream = ({ canonical, handles }) => (stream, address, length) => {
  const count = canonical.toNumber(length);
  handles.get(stream).chunks.push(canonical.bytes(canonical.toNumber(address), count).slice());
  return (count << 4) | completed;
};

export const endWriteStream = ({ handles }) => stream => {
  handles.get(stream).ended = true;
  handles.release(stream);
};
