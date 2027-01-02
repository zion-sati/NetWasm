// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes } from "./host-canonical-memory.test-support.mjs";
import { area, blocked, dropped, httpProgram as program, result, turn } from "./host-http.test-support.mjs";

const errors = { invalidSyntax: 0, forbidden: 1, invalidUri: 19, incomplete: 25, internal: 38 };
const latin = new TextEncoder();

// A response whose body gives the chunks.
function chunkedResponse(chunks, { end = true, status = 200, headers = {} } = {}) {
  const body = new ReadableStream({
    pull(controller) {
      const chunk = chunks.shift();
      if (chunk instanceof Error) controller.error(chunk);
      else if (chunk !== undefined) controller.enqueue(latin.encode(chunk));
      else if (end) controller.close();
    },
  }, { highWaterMark: 0 });
  return new Response(body, { status, headers });
}

for (const bits of pointerSizes) {
  test(`a request and its response, ${bits}-bit`, async () => {
    const calls = [];
    const response = chunkedResponse(["hello ", "", "world"], { status: 201, headers: { "x-reply": "yes" } });
    const app = program(bits, async (url, { body, headers, method }) => {
      calls.push([url, method, new TextDecoder().decode(body), headers.get("x-ask")]);
      return response;
    });
    const { request, sent } = app.request({ headers: [["x-ask", latin.encode("why")]], body: ["ab", "", "c"] });
    app.address(request);
    assert.equal(app.call.setMethod(request, 2, app.core(0), app.core(0)), 0);
    const reply = await app.send(request);
    assert.deepEqual(calls, [["http://example.org/a?b=c", "POST", "abc", "why"]]);
    assert.equal(await sent(), "sent");
    assert.equal(app.call.getStatusCode(reply), 201);
    const headers = app.call.getHeaders(reply);
    assert.deepEqual(app.entries(headers), [["x-reply", "yes"]]);
    app.call.dropResource(headers);
    const { body, trailers } = app.consume(reply);
    // The rest of a chunk stays for the next read.
    assert.equal(await app.read(body, 4), "hell");
    assert.equal(await app.read(body, 100), "o ");
    assert.equal(await app.read(body, 100), "world");
    assert.equal(await app.read(body, 100), null);
    assert.equal(await app.read(body, 100), null);
    app.streams.endRead(body);
    assert.equal(await trailers(), "none");
    assert.equal(app.http.resources.count, 0);
    assert.deepEqual(app.failures, []);
  });

  test(`a failed request, ${bits}-bit`, async () => {
    const app = program(bits, async () => { throw new TypeError("fetch failed", { cause: new Error("refused") }); });
    const { request, sent } = app.request();
    const expected = { error: errors.internal, message: "fetch failed: refused" };
    assert.deepEqual(await app.send(app.address(request, { scheme: 1 })), expected);
    assert.deepEqual(await sent(), expected);
    const other = app.request().request;
    assert.deepEqual(await app.send(other), { error: errors.invalidUri }, "a request without an authority");
  });
}

test("fields are checked", () => {
  const app = program(32);
  const value = latin.encode("v");
  assert.deepEqual(app.fields([["bad name", value]]), { error: errors.invalidSyntax });
  assert.deepEqual(app.fields([["Connection", value]]), { error: errors.forbidden });
  for (const byte of [0, 10, 13]) assert.deepEqual(app.fields([["good", Uint8Array.of(65, byte)]]), { error: errors.invalidSyntax });
  assert.deepEqual(app.entries(app.fields([])), []);
});

test("a request's parts are checked", async () => {
  let sent;
  const app = program(32, async (url, { method }) => {
    sent = [url, method];
    return new Response(null, { status: 204 });
  });
  const { request } = app.request();
  const { call, text } = app;
  assert.equal(call.setMethod(request, 9, ...text("a b")), 1);
  assert.equal(call.setMethod(request, 9, ...text("PURGE")), 0);
  assert.equal(call.setScheme(request, 1, 2, ...text("1x")), 1);
  assert.equal(call.setScheme(request, 1, 2, ...text("ftp")), 0);
  assert.equal(call.setAuthority(request, 1, ...text("a/b")), 1);
  assert.equal(call.setAuthority(request, 1, ...text("example.org")), 0);
  assert.equal(call.setPathWithQuery(request, 1, ...text("/a b")), 1);
  assert.equal(call.setPathWithQuery(request, 1, ...text("/x")), 0);
  // Without a scheme and a path, it is https and the root.
  assert.equal(call.setScheme(request, 0, 0, 0, 0), 0);
  assert.equal(call.setPathWithQuery(request, 0, 0, 0), 0);
  const response = await app.send(request);
  assert.deepEqual(sent, ["https://example.org/", "PURGE"]);
  const { body, trailers } = app.consume(response);
  assert.equal(await app.read(body, 8), null, "a response without a body");
  assert.equal(await trailers(), "none");
});

test("a request with trailers is not sent", async () => {
  const app = program(32, () => { throw new Error("sent"); });
  const withTrailers = entries => () => {
    const fields = app.fields(entries);
    app.memory.canonical.view().setUint8(area + 8, 1);
    app.memory.canonical.view().setInt32(area + 12, fields, true);
  };
  const failing = app.request({ trailersFail: true }).request;
  assert.deepEqual(await app.send(app.address(failing)), { error: errors.internal, message: "the request trailers failed" });
  const some = app.request({ trailers: withTrailers([["x-sum", latin.encode("1")]]) }).request;
  assert.deepEqual(await app.send(app.address(some)), { error: errors.internal, message: "fetch cannot send request trailers" });
  const none = app.request({ trailers: withTrailers([]) }).request;
  assert.deepEqual(await app.send(app.address(none)), { error: errors.internal, message: "sent" });
  assert.equal(app.http.resources.count, 0);
});

test("a body that breaks off ends, and its trailers tell", async () => {
  const app = program(32, async () => chunkedResponse(["ab", new Error("reset")]));
  const { body, trailers } = app.consume(await app.send(app.address(app.request().request)));
  const told = trailers();
  assert.equal(await app.read(body, 8), "ab");
  assert.equal(await app.read(body, 8), null);
  assert.deepEqual(await told, { error: errors.incomplete });
});

test("a call the program cancels ends the request and writes nothing", async () => {
  let signal;
  const app = program(32, (_url, options) => new Promise((_, reject) => {
    ({ signal } = options);
    signal.addEventListener("abort", () => reject(signal.reason));
  }));
  const status = app.call.send(app.address(app.request().request), app.core(result));
  await turn();
  app.memory.canonical.view().setUint8(result, 77);
  assert.equal(app.waits.subtasks.cancel(status >>> 4), 4);
  assert.equal(signal.aborted, true);
  await turn();
  assert.equal(app.memory.canonical.view().getUint8(result), 77);
  assert.deepEqual(app.failures, []);
});

// One body that has more to come: ended by the program, and by the end of the instance.
const endings = {
  "the program ends": (app, body) => app.streams.endRead(body),
  "the instance ends": app => app.host.closing.forEach(close => close()),
};
for (const [name, end] of Object.entries(endings)) {
  test(`${name} a body that waits for the network`, async () => {
    let signal;
    const app = program(32, async (_url, options) => {
      ({ signal } = options);
      return chunkedResponse(["ab"], { end: false });
    });
    const { body } = app.consume(await app.send(app.address(app.request().request)));
    assert.equal(await app.read(body, 8), "ab");
    assert.equal(app.streams.read(body, area, 8), blocked);
    end(app, body);
    assert.equal(signal.aborted, true);
    await turn();
    assert.deepEqual(app.failures, []);
  });
}

test("a read that ended leaves what arrives to the next", async () => {
  let arrive;
  const app = program(32);
  const items = [new Promise(resolve => { arrive = resolve; }), { done: true }];
  const body = app.streams.give({ next: async () => items.shift(), return: async () => {} });
  const set = app.waits.waitables.createSet();
  app.waits.waitables.join(body, set);
  assert.equal(app.streams.read(body, area, 8), blocked);
  // The program waited in the middle of a call, which ends the read.
  assert.equal(app.waits.waitables.waitInPlace(set, result), 0);
  arrive({ done: false, value: latin.encode("late") });
  await turn();
  assert.equal(app.waits.waitables.take(set), undefined);
  app.waits.waitables.join(body, 0);
  assert.equal(await app.read(body, 8), "late");
  assert.equal(await app.read(body, 8), null);
});

// The program has not heard of a read that finished: cancelling it gives its result, and no event follows.
test("a cancelled read gives what arrived for it", async () => {
  let arrive;
  const app = program(32);
  const next = () => new Promise(resolve => { arrive = resolve; });
  const body = app.streams.give({ next, return: async () => {} });
  assert.equal(app.streams.read(body, area, 8), blocked);
  assert.equal(app.streams.cancelRead(body), 2);
  const set = app.waits.waitables.createSet();
  app.waits.waitables.join(body, set);
  assert.equal(app.streams.read(body, area, 8), blocked);
  arrive({ done: false, value: latin.encode("ab") });
  await turn();
  assert.equal(app.streams.cancelRead(body), 2 << 4);
  assert.equal(app.waits.waitables.take(set), undefined);
  app.waits.waitables.join(body, 0);
  app.streams.endRead(body);
  assert.deepEqual(app.failures, []);
});

test("a source that throws fails the instance", async () => {
  const app = program(32);
  const fault = new Error("fault");
  const body = app.streams.give({ next: async () => { throw fault; }, return: async () => { throw fault; } });
  assert.equal(app.streams.read(body, area, 8), blocked);
  await turn();
  app.streams.endRead(body);
  await turn();
  assert.deepEqual(app.failures, [fault, fault]);
});

test("a body is written while the host waits for it", async () => {
  const app = program(32);
  const ends = app.streams.open();
  const [written, source] = [Number(ends >> 32n), app.streams.take(Number(ends & 0xffff_ffffn))];
  const chunks = [];
  const reading = (async () => { for await (const chunk of source) chunks.push(new TextDecoder().decode(chunk)); })();
  for (const chunk of ["ab", "c"]) {
    await turn();
    app.streams.write(written, ...app.text(chunk));
  }
  await turn();
  app.streams.endWrite(written);
  await reading;
  assert.deepEqual(chunks, ["ab", "c"]);
});

test("a wait in the middle of a call leaves a body that is still being written open", async () => {
  const app = program(32);
  const ends = app.streams.open();
  const [written, source] = [Number(ends >> 32n), app.streams.take(Number(ends & 0xffff_ffffn))];
  const reading = source.next();
  const set = app.waits.waitables.createSet();
  app.waits.waitables.join(written, set);
  app.waits.waitables.waitInPlace(set, result);
  app.waits.waitables.join(written, 0);
  await turn();
  app.streams.write(written, ...app.text("rest"));
  app.streams.endWrite(written);
  assert.equal(new TextDecoder().decode((await reading).value), "rest");
  assert.equal((await source.next()).done, true);
});

test("what the host no longer reads is refused", async () => {
  const app = program(32);
  const ends = app.streams.open();
  const source = app.streams.take(Number(ends & 0xffff_ffffn));
  const written = Number(ends >> 32n);
  await source.return();
  assert.equal(app.streams.write(written, ...app.text("x")), dropped);
  assert.throws(() => app.streams.cancelWrite(written), /no stream write/);
  app.streams.endWrite(written);
});

test("a future that was not written cannot end", () => {
  const app = program(32);
  const writer = Number(app.futures.open() >> 32n);
  assert.throws(() => app.futures.endWrite(writer), WebAssembly.RuntimeError);
  app.host.closing.forEach(close => close());
});

test("a future the program waits for in vain gives its value to the next read", async () => {
  let settle;
  const app = program(32);
  const future = app.futures.give(new Promise(resolve => { settle = resolve; }));
  const read = [];
  assert.equal(app.futures.read(future, value => read.push(value)), blocked);
  const set = app.waits.waitables.createSet();
  app.waits.waitables.join(future, set);
  app.waits.waitables.waitInPlace(set, result);
  settle(5);
  await turn();
  assert.deepEqual(read, []);
  assert.equal(app.futures.read(future, value => read.push(value)), 0);
  assert.deepEqual(read, [5]);
});

test("requests go through the page's own fetch", async context => {
  context.mock.method(globalThis, "fetch", async () => new Response(null, { status: 204 }));
  const app = program(32);
  assert.equal(app.call.getStatusCode(await app.send(app.address(app.request().request))), 204);
});
