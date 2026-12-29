// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import { programMemory } from "./host-canonical-memory.test-support.mjs";

const parameters = 0;
const result = 512;
export const buffer = 1024;
export const returned = 2;
const dropped = 1;
export const read = 1;
export const write = 2;
export const create = 1;
// The error-code cases the tests meet.
export const errors = { badDescriptor: 2, exist: 6, io: 12, noEntry: 19, notEmpty: 24, notPermitted: 30, readOnly: 32 };

// A program with files, as its C# calls the host: numbers and addresses in memory. `createFiles` makes what the functions
// of `helpers`, one an import, work on.
export function fileProgram(bits, helpers, createFiles) {
  const memory = programMemory(bits);
  const { canonical, core } = memory;
  const size = bits / 8;
  const failures = [];
  const host = { closing: [], fail: cause => failures.push(cause), halt: cause => failures.push(cause), serving: undefined };
  const files = createFiles(host, canonical);
  const call = Object.fromEntries(Object.entries(helpers).map(([name, serve]) => [name, serve(files)]));
  const i32 = address => canonical.view().getInt32(address, true);
  const byte = address => canonical.view().getUint8(address);
  const errorOr = (payload, value) => byte(result) === 0 ? value() : { error: byte(result + payload) };
  const outcome = (state, value = () => "ok", payload = size) => {
    assert.equal(state, returned);
    return errorOr(payload, value);
  };
  // A string argument: its address and length.
  const text = value => {
    canonical.writeString(buffer, value);
    return memory.pair(buffer).map(core);
  };
  call.getDirectories(core(result));
  const [list, count] = memory.pair(result);
  const directories = new Map(Array.from({ length: count }, (_, index) =>
    [memory.string(list + index * size * 3 + size), i32(list + index * size * 3)]));
  const root = directories.get("/");
  const setTime = (address, seconds) => {
    canonical.view().setUint8(address, seconds === undefined ? 0 : 2);
    if (seconds === undefined) return;
    canonical.view().setBigInt64(address + 8, seconds, true);
    canonical.view().setUint32(address + 16, 500_000_000, true);
  };
  const readFuture = future => {
    assert.equal(call.readOutcome(future, core(result)), 0);
    const value = errorOr(size, () => "ok");
    call.dropOutcome(future);
    return value;
  };
  const statusOf = state => outcome(state, () => {
    const fields = result + 8 + size * 4;
    const time = index => byte(fields + 16 + index * 24) === 0 ? undefined
      : [canonical.view().getBigInt64(fields + 24 + index * 24, true), canonical.view().getUint32(fields + 32 + index * 24, true)];
    return {
      type: byte(result + 8),
      links: canonical.view().getBigUint64(fields, true),
      size: canonical.view().getBigUint64(fields + 8, true),
      times: [time(0), time(1), time(2)],
    };
  }, 8);
  return {
    call, canonical, core, directories, failures, host, root, text,
    open(path, { directory = root, flags = 0, access = read } = {}) {
      canonical.view().setInt32(parameters, directory, true);
      canonical.view().setUint8(parameters + 4, 1);
      canonical.writeString(parameters + 8, path);
      canonical.view().setUint8(parameters + 8 + size * 2, flags);
      canonical.view().setUint8(parameters + 9 + size * 2, access);
      return outcome(call.openAt(core(parameters), core(result)), () => i32(result + size));
    },
    // Calls that take a directory and a path.
    change: (name, path) => outcome(call[name](root, ...text(path), core(result))),
    readlink: path => outcome(call.readlinkAt(root, ...text(path), core(result)), () => memory.string(result + size)),
    rename(from, to) {
      canonical.view().setInt32(parameters, root, true);
      canonical.writeString(parameters + size, from);
      canonical.view().setInt32(parameters + size * 3, root, true);
      canonical.writeString(parameters + size * 4, to);
      return outcome(call.renameAt(core(parameters), core(result)));
    },
    symlink(target, path) {
      canonical.view().setInt32(parameters, root, true);
      canonical.writeString(parameters + size, target);
      canonical.writeString(parameters + size * 3, path);
      return outcome(call.symlinkAt(core(parameters), core(result)));
    },
    setTimes(path, access, modification) {
      canonical.view().setInt32(parameters, root, true);
      canonical.view().setUint8(parameters + 4, 1);
      canonical.writeString(parameters + 8, path);
      setTime(parameters + 8 + size * 2, access);
      setTime(parameters + 32 + size * 2, modification);
      return outcome(call.setTimesAt(core(parameters), core(result)));
    },
    stat: file => statusOf(call.stat(file, core(result))),
    statAt: (path, follow = 1) => statusOf(call.statAt(root, follow, ...text(path), core(result))),
    resize: (file, length) => outcome(call.setSize(file, length, core(result))),
    sync: file => outcome(call.sync(file, core(result))),
    write(file, offset, ...chunks) {
      const ends = call.createWriteStream();
      const [readable, writable] = [Number(ends & 0xffff_ffffn), Number(ends >> 32n)];
      const future = call.writeFile(file, readable, offset);
      for (const chunk of chunks) {
        canonical.bytes(buffer, chunk.length).set(chunk);
        assert.equal(call.writeFileStream(writable, core(buffer), core(chunk.length)), chunk.length << 4);
        // The program may use its buffer again at once.
        canonical.bytes(buffer, chunk.length).fill(0xff);
      }
      call.endWriteStream(writable);
      return readFuture(future);
    },
    startRead(file, offset = 0n) {
      call.readFile(file, offset, core(result));
      return { stream: i32(result), future: i32(result + 4) };
    },
    // Reads to the end, `length` bytes at a time.
    read(file, offset, length = 64) {
      const { stream, future } = this.startRead(file, offset);
      const bytes = [];
      for (let state; (state = call.readFileStream(stream, core(buffer), core(length))) !== dropped;) {
        assert.equal(state & 0xf, 0);
        bytes.push(...canonical.bytes(buffer, state >> 4));
      }
      call.dropReadStream(stream);
      return { bytes, end: readFuture(future) };
    },
    list(directory, capacity = 2) {
      call.readDirectory(directory, core(result));
      const [stream, future] = [i32(result), i32(result + 4)];
      const entries = [];
      for (let state; (state = call.readDirectoryStream(stream, core(buffer), core(capacity))) !== dropped;) {
        for (let index = 0; index < state >> 4; index++) {
          const entry = buffer + index * size * 6;
          entries.push([memory.string(entry + size * 4), byte(entry)]);
        }
      }
      call.dropReadStream(stream);
      return { entries, end: readFuture(future) };
    },
    readFuture,
  };
}
