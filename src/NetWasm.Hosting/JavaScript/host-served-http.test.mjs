// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes } from "./host-canonical-memory.test-support.mjs";
import { area, blocked, httpProgram, result, turn } from "./host-http.test-support.mjs";
import { suppliedClass } from "./host-served-classes.mjs";
import { readServedOutcome, readServedTrailers, serveSend } from "./host-served-http.mjs";
import * as types from "./http-messages.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const bytes = text => new TextEncoder().encode(text);
const text = value => new TextDecoder().decode(value);
const entries = fields => fields.copyAll().map(([name, value]) => [name, text(value)]);
const none = { tag: "ok" };
const failed = payload => Object.assign(new Error("failed"), { payload });
const respond = (body, { headers = [], status = 200, trailers = none } = {}) => {
  const [response] = types.Response.new(types.Fields.fromList(headers), body, trailers);
  response.setStatusCode(status);
  return response;
};

// A program whose requests `send` gets.
const program = (send, bits = 32) => httpProgram(bits, undefined, (http, host) => ({
  send: serveSend(http, host, types, send),
  readOutcomeFuture: readServedOutcome(http),
  readTrailersFuture: readServedTrailers(http),
}));
const request = (app, options) => app.address(app.request(options).request);

for (const bits of pointerSizes) {
  test(`the app gets a request and gives a response, ${bits}-bit`, async () => {
    const calls = [];
    const app = program(async (request, { Request }) => {
      const [body, trailers] = Request.consumeBody(request, Promise.resolve(none));
      const chunks = [];
      for await (const chunk of body) chunks.push(text(chunk));
      calls.push([request.getMethod(), request.getScheme(), request.getAuthority(), request.getPathWithQuery(),
        entries(request.getHeaders()), chunks, await trailers, request.getOptions()]);
      return respond(["hello ", [], "world"].map(chunk => typeof chunk === "string" ? bytes(chunk) : chunk),
        { headers: [["x-reply", bytes("yes")]], status: 201 });
    }, bits);
    const { request: asked, sent } = app.request({ headers: [["x-ask", bytes("why")]], body: ["ab", "c"] });
    const reply = await app.send(app.address(asked));
    assert.deepEqual(calls, [[{ tag: "get" }, { tag: "HTTP" }, "example.org", "/a?b=c", [["x-ask", "why"]], ["ab", "c"],
      { tag: "ok", val: undefined }, undefined]]);
    assert.equal(await sent(), "sent");
    assert.equal(app.call.getStatusCode(reply), 201);
    const headers = app.call.getHeaders(reply);
    assert.deepEqual(app.entries(headers), [["x-reply", "yes"]]);
    app.call.dropResource(headers);
    const { body, trailers } = app.consume(reply);
    assert.equal(await app.read(body, 4), "hell");
    assert.equal(await app.read(body, 100), "o ");
    assert.equal(await app.read(body, 100), "world");
    assert.equal(await app.read(body, 100), null);
    app.streams.endRead(body);
    assert.equal(await trailers(), "none");
    assert.equal(app.http.resources.count, 0);
    assert.deepEqual(app.failures, []);
  });

  test(`the app's errors reach the program with their values, ${bits}-bit`, async () => {
    const size = bits / 8;
    let payload;
    const app = program(() => { throw failed(payload); }, bits);
    const view = () => app.memory.canonical.view();
    const start = result + 16;
    const fail = async value => {
      payload = value;
      return (await app.send(request(app))).error;
    };
    assert.equal(await fail({ tag: "DNS-timeout" }), 0);
    assert.equal(await fail({ tag: "DNS-error", val: { rcode: "NX", infoCode: 3 } }), 1);
    assert.deepEqual([app.memory.string(start + size), view().getUint16(start + size * 3 + 2, true)], ["NX", 3]);
    assert.equal(await fail({ tag: "HTTP-request-body-size", val: 5n }), 17);
    assert.deepEqual([view().getUint8(start), view().getBigUint64(start + 8, true)], [1, 5n]);
    assert.equal(await fail({ tag: "HTTP-request-header-size", val: undefined }), 22);
    assert.equal(view().getUint8(start), 0);
    assert.equal(await fail({ tag: "HTTP-response-header-size", val: { fieldName: "x", fieldSize: 9 } }), 27);
    assert.deepEqual([app.memory.string(start + size), view().getUint32(start + size * 3 + 4, true)], ["x", 9]);
    assert.equal(await fail({ tag: "loop-detected" }), 36);
    payload = { tag: "internal-error", val: "why" };
    const { request: asked, sent } = app.request();
    assert.deepEqual(await app.send(app.address(asked)), { error: 38, message: "why" });
    assert.deepEqual(await sent(), { error: 38, message: "why" });
    assert.deepEqual(app.failures, []);
  });
}

test("a response's trailers reach the program", async () => {
  const app = program(() => respond(undefined, { trailers: { tag: "ok", val: types.Fields.fromList([["x-sum", bytes("1")]]) } }));
  const { body, trailers } = app.consume(await app.send(request(app)));
  assert.equal(await app.read(body, 8), null);
  assert.equal(await trailers(), "some");
  assert.deepEqual(app.entries(app.i32(area + 12)), [["x-sum", "1"]]);
});

test("a body that breaks off ends, and its trailers tell", async () => {
  const app = program(() => respond([bytes("ab")], { trailers: Promise.resolve({ tag: "err", val: { tag: "HTTP-response-incomplete" } }) }));
  const { body, trailers } = app.consume(await app.send(request(app)));
  assert.equal(await app.read(body, 8), "ab");
  assert.equal(await app.read(body, 8), null);
  assert.deepEqual(await trailers(), { error: 25 });
});

test("the trailers of a request reach the app", async () => {
  const seen = [];
  const app = program(async (request, { Request }) => {
    const { tag, val } = await Request.consumeBody(request, none)[1];
    seen.push(tag === "ok" ? entries(val) : val);
    return respond();
  });
  const trailers = () => {
    const fields = app.fields([["x-sum", bytes("1")]]);
    app.memory.canonical.view().setUint8(area + 8, 1);
    app.memory.canonical.view().setInt32(area + 12, fields, true);
  };
  await app.send(request(app, { trailers }));
  await app.send(request(app, { trailersFail: true }));
  assert.deepEqual(seen, [[["x-sum", "1"]], { tag: "internal-error", val: "the request trailers failed" }]);
});

test("a response that comes after the program stopped waiting is let go", async () => {
  let answer;
  let returned = 0;
  const body = { next: () => new Promise(() => {}), return: async () => { returned++; }, [Symbol.asyncIterator]() { return this; } };
  const app = program(() => new Promise((resolve, reject) => { answer = { reject, resolve }; }));
  const cancel = async () => {
    const status = app.call.send(request(app), app.core(result));
    await turn();
    assert.equal(app.waits.subtasks.cancel(status >>> 4), 4);
  };
  await cancel();
  answer.resolve(respond(body));
  await turn();
  assert.equal(returned, 1);
  await cancel();
  answer.reject(failed({ tag: "connection-refused" }));
  await turn();
  assert.deepEqual(app.failures, []);
});

test("a body the program stops reading is let go", async () => {
  const closed = [];
  const streams = {
    generator: (async function* () { try { yield bytes("ab"); yield bytes("cd"); } finally { closed.push("generator"); } })(),
    readable: new ReadableStream({ pull: controller => controller.enqueue(bytes("ab")), cancel() { closed.push("readable"); } }),
    plain: { [Symbol.iterator]: () => ({ next: () => ({ done: false, value: bytes("ab") }) }) },
  };
  for (const stream of Object.values(streams)) {
    const app = program(() => respond(stream));
    const { body } = app.consume(await app.send(request(app)));
    assert.equal(await app.read(body, 8), "ab");
    app.streams.endRead(body);
    await turn();
    assert.deepEqual(app.failures, []);
  }
  assert.deepEqual(closed, ["generator", "readable"]);
});

// Each ends the session with the function's name and what is wrong.
const mistakes = {
  "it throws an error without a payload": [() => { throw new Error("oops"); }, /oops/],
  "its error has no such tag": [() => { throw failed({ tag: "unknown" }); }, /failed/],
  "it returns no response": [() => undefined, /not a Response of wasi:http\/types/],
  "the trailers are none": [() => respond(undefined, { trailers: {} }), /not \{ tag/],
  "the trailers have an unknown error": [() => respond(undefined, { trailers: { tag: "err", val: { tag: "x" } } }), /error-code of wasi:http\/types/],
  "the trailers fail": [() => respond(undefined, { trailers: Promise.reject(new Error("late")) }), /late/],
};
for (const [name, [send, message]] of Object.entries(mistakes)) {
  test(`a client's mistake ends the session: ${name}`, async () => {
    const app = program(send);
    app.call.send(request(app), app.core(result));
    await turn();
    assert.equal(app.failures.length, 1);
    assert.ok(app.failures[0] instanceof NetWasmHostError);
    assert.match(app.failures[0].message, /^wasi:http\/client send failed: /);
    assert.match(app.failures[0].message, message);
  });
}

for (const [name, chunks] of Object.entries({
  "yields text": ["text"],
  "fails": { [Symbol.asyncIterator]: () => ({ next: async () => { throw new Error("reset"); } }) },
})) {
  test(`a body that ${name} ends the session`, async () => {
    const app = program(() => respond(chunks));
    const { body } = app.consume(await app.send(request(app)));
    assert.equal(app.streams.read(body, area, 8), blocked);
    await turn();
    assert.match(app.failures[0].message, /^wasi:http\/client send failed: (a byte stream's source|reset)/);
  });
}

test("a module's class is given as it is", () => {
  const modules = { "wasi:http/types": types, empty: undefined };
  assert.equal(suppliedClass(modules, "wasi:http/types", "Fields"), types.Fields);
  for (const [module, name] of [["wasi:http/types", "None"], ["empty", "Fields"], ["toString", "Fields"]]) {
    assert.throws(() => suppliedClass(modules, module, name), new NetWasmHostError(`modules["${module}"] has no class ${name}`));
  }
});
