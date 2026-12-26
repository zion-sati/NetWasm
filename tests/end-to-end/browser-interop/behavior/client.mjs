// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:http/client, bundled into the generated host. It sends with fetch, and counts what it sent. It is not
// told when C# stops waiting, so a request the server never answers has a limit of its own. The one that asks whether that
// request ended waits longer.

const limit = path => /\/(?:hang|stall)\?/u.test(path) ? 4_000 : 20_000;

globalThis.behaviorState ??= {};
globalThis.behaviorState.ownRequests = 0;

const failure = (tag, cause) => ({ tag, ...(cause === undefined ? {} : { val: String(cause.message ?? cause) }) });
const bytes = text => new TextEncoder().encode(text);
const text = value => new TextDecoder().decode(value);

async function readAll(body) {
  const chunks = [];
  for await (const chunk of body) chunks.push(chunk);
  return new Blob(chunks);
}

export async function send(request, { Fields, Request, Response }) {
  globalThis.behaviorState.ownRequests++;
  const method = request.getMethod();
  const url = `${request.getScheme().tag.toLowerCase()}://${request.getAuthority()}${request.getPathWithQuery()}`;
  const headers = request.getHeaders().copyAll().map(([name, value]) => [name, text(value)]);
  const contents = await readAll(Request.consumeBody(request, { tag: "ok" })[0]);
  const answer = await fetch(url, {
    method: method.val ?? method.tag.toUpperCase(),
    headers,
    body: contents.size === 0 ? undefined : contents,
    signal: AbortSignal.timeout(limit(request.getPathWithQuery())),
  }).catch(cause => { throw Object.assign(new Error("not sent", { cause }), { payload: failure("internal-error", cause) }); });

  // The end of the body tells whether all of it came.
  let end;
  const trailers = new Promise(resolve => { end = resolve; });
  async function* body() {
    const reader = answer.body?.getReader();
    let outcome = { tag: "err", val: failure("HTTP-response-incomplete") };
    try {
      for (;;) {
        const { done, value } = await (reader?.read() ?? { done: true });
        if (done) break;
        yield value;
      }
      outcome = { tag: "ok" };
    } catch {
      // The outcome tells C#.
    } finally {
      end(outcome);
      reader?.cancel().catch(() => {});
    }
  }
  const [response] = Response.new(Fields.fromList([...answer.headers].map(([name, value]) => [name, bytes(value)])), body(), trailers);
  response.setStatusCode(answer.status);
  return response;
}
