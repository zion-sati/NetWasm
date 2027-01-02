// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A program for the tests of wasi:http in a generated host.

import assert from "node:assert/strict";
import { programMemory } from "./host-canonical-memory.test-support.mjs";
import * as messages from "./host-http-messages.mjs";
import { send } from "./host-http-send.mjs";
import { createHttp } from "./host-http.mjs";
import { createWaits } from "./host-waits.mjs";

export const result = 512;
export const area = 2048;
export const blocked = -1;
export const dropped = 1;
const buffer = 1024;
const returned = 2;
const events = { subtask: 1, streamRead: 2, futureRead: 4 };
export const turn = () => new Promise(resolve => setTimeout(resolve, 0));

// A program that sends requests through `fetch`, as its C# calls the host: numbers and addresses in memory. `served` gives
// the calls an app's own client takes over.
export function httpProgram(bits, fetch, served = () => ({})) {
  const memory = programMemory(bits);
  const { canonical, core } = memory;
  const size = bits / 8;
  const failures = [];
  const host = { closing: [], fail: cause => failures.push(cause) };
  const waits = createWaits(host, canonical);
  waits.waitables.observe(() => {});
  const http = createHttp(host, canonical, waits, fetch);
  const { readFuture: _read, takeResource: _take, ...others } = messages;
  const call = Object.fromEntries(Object.entries({ ...others, send }).map(([name, serve]) => [name, serve(http)]));
  Object.assign(call, served(http, host));
  const { streams, futures } = http;
  const i32 = address => canonical.view().getInt32(address, true);
  const byte = address => canonical.view().getUint8(address);
  const text = value => {
    canonical.writeString(buffer, value);
    return memory.pair(buffer).map(core);
  };
  const split = ends => [Number(ends >> 32n), Number(ends & 0xffff_ffffn)];
  // Waits for the event of one waitable.
  const event = async (handle, code) => {
    const set = waits.waitables.createSet();
    waits.waitables.join(handle, set);
    for (let turns = 0; turns < 100; turns++) {
      const found = waits.waitables.take(set);
      if (found !== undefined) {
        waits.waitables.join(handle, 0);
        assert.deepEqual(found.slice(0, 2), [code, handle]);
        return found[2];
      }
      await turn();
    }
    throw new Error("no event");
  };
  const outcome = (address, value) => {
    if (byte(address) === 0) return value(address + 8);
    const message = byte(address + 16) === 0 ? undefined : memory.string(address + 16 + size);
    return { error: byte(address + 8), ...(message === undefined ? {} : { message }) };
  };
  const readFuture = async (read, future, value) => {
    if (read(future, core(area)) === blocked) assert.equal(await event(future, events.futureRead), 0);
    futures.endRead(future);
    return outcome(area, value);
  };
  const app = {
    call, core, event, failures, futures, host, http, i32, memory, streams, text, waits,
    fields(entries) {
      canonical.writeList(buffer, entries, size * 4, (address, [name, value]) => {
        canonical.writeString(address, name);
        canonical.writeBytes(address + size * 2, value);
      });
      call.fieldsFromList(...memory.pair(buffer).map(core), core(result));
      return byte(result) === 0 ? i32(result + size) : { error: byte(result + size) };
    },
    entries(fields) {
      call.copyFields(fields, core(result));
      const [list, count] = memory.pair(result);
      return Array.from({ length: count }, (_, index) => {
        const address = list + index * size * 4;
        return [memory.string(address), memory.string(address + size * 2)];
      });
    },
    // Creates a request whose body is written after the host has it, as C# writes one.
    request({ headers = [], body, trailers = () => canonical.view().setUint8(area + 8, 0), trailersFail = false } = {}) {
      const [written, contents] = body === undefined ? [] : split(streams.open());
      const [trailersWritten, trailersGiven] = split(futures.open());
      call.createRequest(app.fields(headers), body === undefined ? 0 : 1, contents ?? 0, trailersGiven, 0, 0, core(result));
      const [request, sent] = [i32(result), i32(result + 4)];
      for (const chunk of body ?? []) {
        const [address, length] = text(chunk);
        assert.equal(streams.write(written, address, length), Number(length) << 4);
      }
      if (body !== undefined) streams.endWrite(written);
      canonical.view().setUint8(area, trailersFail ? 1 : 0);
      trailers();
      assert.equal(call.writeTrailersFuture(trailersWritten, core(area)), 0);
      futures.endWrite(trailersWritten);
      return { request, sent: () => readFuture(call.readOutcomeFuture, sent, () => "sent") };
    },
    address(request, { scheme = 0, authority = "example.org", path = "/a?b=c" } = {}) {
      assert.equal(call.setScheme(request, 1, scheme, core(0), core(0)), 0);
      assert.equal(call.setAuthority(request, 1, ...text(authority)), 0);
      assert.equal(call.setPathWithQuery(request, 1, ...text(path)), 0);
      return request;
    },
    async send(request) {
      const status = call.send(request, core(result));
      assert.equal(status & 0xf, 1);
      assert.equal(await event(status >>> 4, events.subtask), returned);
      waits.subtasks.drop(status >>> 4);
      return outcome(result, i32);
    },
    consume(response) {
      const [read, given] = split(futures.open());
      call.consumeResponse(response, given, core(result));
      const [body, trailers] = [i32(result), i32(result + 4)];
      assert.equal(call.writeOutcomeFuture(read), 0);
      futures.endWrite(read);
      return { body, trailers: () => readFuture(call.readTrailersFuture, trailers, payload => byte(payload) === 0 ? "none" : "some") };
    },
    async read(stream, length) {
      let status = streams.read(stream, core(area), core(length));
      if (status === blocked) status = await event(stream, events.streamRead);
      if (status === dropped) return null;
      assert.equal(status & 0xf, 0);
      return new TextDecoder().decode(canonical.bytes(area, status >>> 4));
    },
  };
  return app;
}
