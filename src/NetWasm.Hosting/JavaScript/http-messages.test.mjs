// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { Fields, Request, Response } from "./http-messages.mjs";

const bytes = text => new TextEncoder().encode(text);
const text = value => new TextDecoder().decode(value);
const entries = fields => fields.copyAll().map(([name, value]) => [name, text(value)]);
const failsWith = payload => error => {
  assert.deepEqual(error.payload, payload);
  return true;
};
const none = Promise.resolve({ tag: "ok" });

test("fields keep their order and names, and find them in any case", () => {
  const fields = Fields.fromList([["Accept", bytes("a")], ["x-b", bytes("b")]]);
  fields.append("accept", bytes("c"));
  assert.deepEqual(entries(fields), [["Accept", "a"], ["x-b", "b"], ["accept", "c"]]);
  assert.deepEqual(fields.get("ACCEPT").map(text), ["a", "c"]);
  assert.equal(fields.has("X-B"), true);
  assert.equal(fields.has("y"), false);
  fields.set("Accept", [bytes("d"), bytes("e")]);
  assert.deepEqual(entries(fields), [["x-b", "b"], ["Accept", "d"], ["Accept", "e"]]);
  assert.deepEqual(fields.getAndDelete("accept").map(text), ["d", "e"]);
  fields.delete("X-B");
  assert.deepEqual(entries(fields), []);
});

test("fields copy what they get and give", () => {
  const value = bytes("a");
  const fields = Fields.fromList([["x", value]]);
  value[0] = 0x62;
  fields.get("x")[0][0] = 0x63;
  fields.copyAll()[0][1][0] = 0x64;
  const clone = fields.clone();
  clone.append("y", bytes("z"));
  assert.deepEqual(entries(fields), [["x", "a"]]);
});

test("fields refuse what is none, and leave what they have", () => {
  const fields = Fields.fromList([["x", bytes("a")]]);
  const invalid = failsWith({ tag: "invalid-syntax" });
  assert.throws(() => fields.append("bad name", bytes("a")), invalid);
  assert.throws(() => fields.delete(""), invalid);
  for (const byte of [0, 10, 13]) assert.throws(() => fields.set("x", [Uint8Array.of(65, byte)]), invalid);
  assert.throws(() => fields.append("x", "text"), { name: "TypeError", message: "a field's value must be a Uint8Array" });
  assert.deepEqual(entries(fields), [["x", "a"]]);
  // The names a program may not send: the app sends them.
  fields.append("Connection", bytes("close"));
});

test("a request has its parts", async () => {
  const headers = Fields.fromList([["x", bytes("a")]]);
  const contents = [bytes("body")];
  const options = {};
  const [request, sent] = Request.new(headers, contents, none, options);
  headers.append("y", bytes("b"));
  assert.deepEqual(entries(request.getHeaders()), [["x", "a"]]);
  assert.throws(() => request.getHeaders().append("y", bytes("b")), failsWith({ tag: "immutable" }));
  assert.equal(request.getOptions(), options);
  assert.deepEqual([request.getMethod(), request.getScheme(), request.getAuthority(), request.getPathWithQuery()],
    [{ tag: "get" }, undefined, undefined, undefined]);
  request.setMethod({ tag: "other", val: "PURGE" });
  request.setScheme({ tag: "HTTPS" });
  request.setAuthority("example.org:80");
  request.setPathWithQuery("/a?b");
  assert.deepEqual([request.getMethod(), request.getScheme(), request.getAuthority(), request.getPathWithQuery()],
    [{ tag: "other", val: "PURGE" }, { tag: "HTTPS" }, "example.org:80", "/a?b"]);
  const plain = failsWith(undefined);
  assert.throws(() => request.setMethod({ tag: "GET" }), plain);
  assert.throws(() => request.setMethod({ tag: "other", val: "a b" }), plain);
  assert.throws(() => request.setScheme({ tag: "other", val: "1" }), plain);
  assert.throws(() => request.setAuthority("a/b"), plain);
  assert.throws(() => request.setPathWithQuery("/a b"), plain);
  request.setScheme(undefined);
  request.setAuthority(undefined);
  assert.deepEqual([request.getScheme(), request.getAuthority()], [undefined, undefined]);
  assert.deepEqual(Request.consumeBody(request, { tag: "ok" }), [contents, none]);
  assert.deepEqual(await sent, { tag: "ok" });
});

test("a response has its parts, and its body is taken once", async () => {
  const [response, sent] = Response.new(Fields.fromList([["x", bytes("a")]]), undefined, none);
  assert.equal(response.getStatusCode(), 200);
  response.setStatusCode(404);
  for (const code of [99, 600, "200"]) assert.throws(() => response.setStatusCode(code), failsWith(undefined));
  assert.equal(response.getStatusCode(), 404);
  assert.deepEqual(entries(response.getHeaders()), [["x", "a"]]);
  const [body, trailers] = Response.consumeBody(response, Promise.resolve({ tag: "ok" }));
  assert.deepEqual([await body[Symbol.asyncIterator]().next(), trailers], [{ done: true, value: undefined }, none]);
  assert.deepEqual(await sent, { tag: "ok" });
  assert.throws(() => Response.consumeBody(response, none), /taken already/);
});
