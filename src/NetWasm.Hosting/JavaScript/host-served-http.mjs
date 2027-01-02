// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Requests that the app sends with its own wasi:http/client. It gets a request as an object of wasi:http/types, whose
// classes are its own or http-messages.mjs, and answers with a response of the same.

import { readFuture, takeResource } from "./host-http-messages.mjs";
import { check, list } from "./host-served-checks.mjs";
import { servedFailure } from "./host-served-functions.mjs";
import { readServedBody } from "./host-served-http-body.mjs";
import { httpOutcomes, writeErrorCode } from "./host-served-http-errors.mjs";

const name = "wasi:http/client send";
// Where the value of a result with an error-code starts.
const valueOffset = 8;

const succeeded = val => ({ tag: "ok", val });

function writeOutcome(canonical, address, { tag, val }, writeValue) {
  const failed = tag === "err";
  canonical.view().setUint8(address, failed ? 1 : 0);
  if (failed) writeErrorCode(canonical, address + valueOffset, val);
  else writeValue(address + valueOffset, val);
}

async function requestTrailers(http, Fields, trailers) {
  const { succeeded: complete, fields } = await trailers;
  if (!complete) return { tag: "err", val: { tag: "internal-error", val: "the request trailers failed" } };
  return succeeded(fields === undefined ? undefined : Fields.fromList(takeResource(http, fields)));
}

function createRequest(http, { Fields, Request }, { authority, contents, headers, method, pathWithQuery, scheme, trailers }) {
  const [request] = Request.new(Fields.fromList(headers), contents, requestTrailers(http, Fields, trailers), undefined);
  request.setMethod(method);
  request.setScheme(scheme);
  request.setAuthority(authority);
  request.setPathWithQuery(pathWithQuery);
  return request;
}

const entriesOf = fields => list(fields.copyAll());

// What the program reads of a response, as host-http-messages.mjs has one.
function readResponse(host, { Response }, response) {
  check(typeof response?.getStatusCode === "function", response, "a Response of wasi:http/types");
  const status = response.getStatusCode();
  const headers = entriesOf(response.getHeaders());
  const [body, trailers] = Response.consumeBody(response, Promise.resolve(succeeded()));
  return {
    status,
    headers,
    body: readServedBody(name, body),
    // The program may never ask for them, so a mistake in them is told here.
    trailers: new Promise(resolve => {
      Promise.resolve(trailers).then(answer => {
        const { tag, val } = httpOutcomes.check(answer);
        resolve({ tag, val: tag === "ok" && val !== undefined ? entriesOf(val) : val });
      }).catch(cause => host.fail(servedFailure(name, cause)));
    }),
  };
}

// `types` are the classes of wasi:http/types, and `send` is the app's. It runs once C# has made the call, and may call C#.
export const serveSend = (http, host, types, send) => (handle, result) => {
  const { canonical, resources } = http;
  const request = takeResource(http, handle);
  return http.subtasks.start(complete => {
    let stopped = false;
    Promise.resolve().then(() => send(createRequest(http, types, request), types))
      .then(response => succeeded(readResponse(host, types, response)), httpOutcomes.thrown)
      .then(async outcome => {
        request.settle(outcome.tag === "ok" ? succeeded() : outcome);
        // A program that stopped waiting has no use for a response that comes later.
        if (stopped) return outcome.val.body?.return();
        return complete(() => writeOutcome(canonical, canonical.toNumber(result), outcome,
          (address, response) => canonical.view().setInt32(address, resources.acquire(response), true)));
      }).catch(cause => host.fail(servedFailure(name, cause)));
    return () => { stopped = true; };
  });
};

export const readServedOutcome = /* @__PURE__ */ readFuture((canonical, address, outcome) =>
  writeOutcome(canonical, address, outcome, () => {}));

// A result<option<fields>, error-code>.
export const readServedTrailers = http => (future, address) => http.futures.read(future, outcome =>
  writeOutcome(http.canonical, http.canonical.toNumber(address), outcome, (target, entries) => {
    const view = http.canonical.view();
    view.setUint8(target, entries === undefined ? 0 : 1);
    if (entries !== undefined) view.setInt32(target + 4, http.resources.acquire(entries), true);
  }));
