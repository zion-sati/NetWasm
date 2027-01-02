// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The files beside a program (its type names, stack trace names and time zones) for a generated host. The program
// opens them itself, from C# that cannot wait, so the host has their bytes before the program starts. They are the only
// files a program with this host can reach.

const directory = "/netwasm-sidecars";
const directoryHandle = 1;
const firstHeld = 2;
const completed = 0;
const dropped = 1;
// The state of an async call that has already returned.
const returned = 2;
const ok = 0;
const failed = 1;
// The error-code cases of wasi:filesystem/types.
const badDescriptor = 2;
const noEntry = 19;
const path = new TextDecoder();

// `files` maps a file's name to its bytes.
export function createProgramFiles(canonical, files) {
  const { pointerSize, toNumber } = canonical;
  // What the program holds by number: an open file's bytes, and a read's bytes and position.
  const held = new Array(firstHeld).fill(undefined);
  const hold = value => held.push(value) - 1;
  return {
    getDirectories(result) {
      canonical.writeList(toNumber(result), files.size === 0 ? [] : [directory], pointerSize * 3, (address, name) => {
        canonical.view().setInt32(address, directoryHandle, true);
        canonical.writeString(address + pointerSize, name);
      });
    },
    openAt(parameters, result) {
      const address = toNumber(parameters);
      const target = toNumber(result);
      const name = path.decode(canonical.bytes(
        canonical.readPointer(address + 8), canonical.readPointer(address + 8 + pointerSize)));
      const contents = files.get(name);
      const view = canonical.view();
      const inDirectory = view.getInt32(address, true) === directoryHandle;
      view.setUint8(target, inDirectory && contents !== undefined ? ok : failed);
      if (!inDirectory) view.setUint8(target + pointerSize, badDescriptor);
      else if (contents === undefined) view.setUint8(target + pointerSize, noEntry);
      else view.setInt32(target + pointerSize, hold(contents), true);
      return returned;
    },
    read(file, offset, result) {
      const address = toNumber(result);
      const view = canonical.view();
      // A read's stream and the future of its outcome: nothing fails once the bytes are here, so any number does.
      view.setInt32(address, hold({ contents: held[file], position: Number(BigInt.asUintN(64, offset)) }), true);
      view.setInt32(address + 4, 1, true);
    },
    readStream(stream, address, length) {
      const reading = held[stream];
      if (reading.position >= reading.contents.length) return dropped;
      const chunk = reading.contents.subarray(reading.position, reading.position + toNumber(length));
      canonical.bytes(toNumber(address), chunk.length).set(chunk);
      reading.position += chunk.length;
      return (chunk.length << 4) | completed;
    },
    // The program drops a read before it starts another, so its number is free again.
    dropStream(stream) {
      held[stream] = undefined;
      while (held.at(-1) === undefined && held.length > firstHeld) held.pop();
    },
    readResult(_future, result) {
      canonical.view().setUint8(toNumber(result), ok);
      return completed;
    },
    dropResult() {},
  };
}
