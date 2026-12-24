// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Sends an HTTP request through fetch, as wasi:http's client does. fetch sends no request trailers and reports no response
// trailers, so a request's must be empty and a response's resolve to none.

import { fieldValueBytes, fieldValueText } from "./field-value-text.mjs";

const nanosecondsPerMillisecond = 1_000_000n;
const maximumTimerDelay = 0x7fffffff;

export const ok = value => Object.freeze({ tag: "ok", val: value });
export const err = value => Object.freeze({ tag: "err", val: value });
export const errorCode = (tag, val) => Object.freeze(val === undefined ? { tag } : { tag, val });

// `contents` is the body's chunks and `trailerFailure` tells why its trailers cannot be sent, or null. Both are read before
// the request is sent. Gives a response's status, headers, body and trailers, or the error code of a request that failed.
// `controller` ends the request and its response.
export async function sendOverFetch(fetch, request, controller = new AbortController()) {
  const { authority, contents, hasContents, headers, method, pathWithQuery, scheme, timeouts = {}, trailerFailure } = request;
  const url = urlOf(scheme ?? { tag: "HTTPS" }, authority, pathWithQuery ?? "/");
  if (url === null) return err(errorCode("HTTP-request-URI-invalid"));
  let body;
  try {
    body = hasContents ? await readBody(contents) : undefined;
    const failure = await trailerFailure();
    if (failure !== null) return err(failure);
  } catch (cause) {
    return err(errorCode("internal-error", failureText(cause)));
  }

  const fields = new Headers();
  for (const [name, value] of headers) fields.append(name, fieldValueText(value));
  let timedOut = false;
  const stopTimer = startTimer(shortest(milliseconds(timeouts.connect), milliseconds(timeouts.firstByte)), () => {
    timedOut = true;
    controller.abort();
  });
  let response;
  try {
    response = await fetch(url, {
      method: method.tag === "other" ? method.val : method.tag.toUpperCase(),
      headers: fields,
      body,
      signal: controller.signal,
    });
  } catch (cause) {
    return err(timedOut ? errorCode("connection-timeout") : errorCode("internal-error", failureText(cause)));
  } finally {
    stopTimer();
  }
  const entries = [];
  response.headers.forEach((value, name) => entries.push([name, fieldValueBytes(value)]));
  return ok({ status: response.status, headers: entries, ...receive(response, milliseconds(timeouts.betweenBytes), controller) });
}

function urlOf(scheme, authority, path) {
  if (scheme.tag === "other" || authority === undefined) return null;
  try {
    return new URL(`${scheme.tag === "HTTP" ? "http" : "https"}://${authority}${path}`).href;
  } catch {
    return null;
  }
}

function milliseconds(duration) {
  return duration === undefined ? undefined
    : Number((duration + nanosecondsPerMillisecond - 1n) / nanosecondsPerMillisecond);
}

function shortest(...values) {
  const defined = values.filter(value => value !== undefined);
  return defined.length === 0 ? undefined : Math.min(...defined);
}

function startTimer(delay, onTimeout) {
  if (delay === undefined) return () => {};
  const timer = setTimeout(onTimeout, Math.min(delay, maximumTimerDelay));
  return () => clearTimeout(timer);
}

async function readBody(contents) {
  const chunks = [];
  for await (const chunk of contents) chunks.push(chunk);
  const body = new Uint8Array(chunks.reduce((total, chunk) => total + chunk.length, 0));
  let offset = 0;
  for (const chunk of chunks) {
    body.set(chunk, offset);
    offset += chunk.length;
  }
  return body;
}

// A fetched response's body streams as the program reads it; its trailers resolve to none once the body ends, or to the
// error that ended it.
function receive(response, betweenBytes, controller) {
  let settleTrailers;
  const trailers = new Promise(resolve => { settleTrailers = resolve; });
  async function* body() {
    const reader = response.body?.getReader();
    if (reader === undefined) {
      settleTrailers(ok(undefined));
      return;
    }
    let completed = false;
    try {
      for (;;) {
        let timedOut = false;
        const stopTimer = startTimer(betweenBytes, () => {
          timedOut = true;
          controller.abort();
        });
        let next;
        try {
          next = await reader.read();
        } catch {
          settleTrailers(err(errorCode(timedOut ? "connection-read-timeout" : "HTTP-response-incomplete")));
          return;
        } finally {
          stopTimer();
        }
        if (next.done) {
          completed = true;
          settleTrailers(ok(undefined));
          return;
        }
        yield next.value;
      }
    } finally {
      // A reader that stops early cancels the rest of the body.
      if (!completed) {
        settleTrailers(err(errorCode("HTTP-response-incomplete")));
        await reader.cancel().catch(() => {});
      }
    }
  }
  const chunks = body();
  return {
    body: Object.freeze({
      next: () => chunks.next(),
      // Ends a read that waits for the network too, which the generator alone would finish first.
      return() {
        controller.abort();
        return chunks.return();
      },
      [Symbol.asyncIterator]() { return this; },
    }),
    trailers,
  };
}

// A failure's message followed by its causes' messages: Node's fetch fails with "fetch failed" and keeps the reason,
// such as a refused connection, in its cause. A cause seen before ends the chain.
function failureText(cause) {
  const seen = new Set();
  for (let current = cause; current !== undefined && current !== null && !seen.has(current); current = current.cause) {
    seen.add(current);
  }
  return [...seen].map(current => String(current.message ?? current)).join(": ");
}
