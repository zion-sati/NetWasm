// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The functions of wasi:http/types that make a request and read a response, for createHttp's state. Fields are a list of
// names and values. Each generated line calls the function it needs.

import { readText } from "./host-canonical-text.mjs";
import { isForbiddenFieldName } from "./forbidden-header-filter.mjs";
import {
  methods, readEntries, readTrailers, schemes, writeEntries, writeFieldsOutcome, writeOutcome, writeTrailers,
} from "./host-http-types.mjs";

const accepted = 0;
const refused = 1;
const tokenPattern = /^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$/u;
const schemePattern = /^[A-Za-z][A-Za-z0-9+.-]*$/u;
const pathPattern = /^[^\s\u0000-\u001f\u007f]*$/u;
const authorityPattern = /^[^\s\u0000-\u001f\u007f/?#]+$/u;

export const dropResource = ({ resources }) => resource => resources.release(resource);

// Takes a resource the program gives away.
export function takeResource({ resources }, handle) {
  const resource = resources.get(handle);
  resources.release(handle);
  return resource;
}

const fieldsError = entries => {
  for (const [name, value] of entries) {
    if (!tokenPattern.test(name)) return "invalid-syntax";
    if (isForbiddenFieldName(name)) return "forbidden";
    if (value.some(byte => byte === 0x0a || byte === 0x0d || byte === 0)) return "invalid-syntax";
  }
  return undefined;
};

export const fieldsFromList = ({ canonical, resources }) => (address, count, result) => {
  const entries = readEntries(canonical, canonical.toNumber(address), canonical.toNumber(count));
  const error = fieldsError(entries);
  writeFieldsOutcome(canonical, canonical.toNumber(result),
    error === undefined ? { tag: "ok", val: resources.acquire(entries) } : { tag: "err", val: error });
};

export const copyFields = ({ canonical, resources }) => (fields, result) =>
  writeEntries(canonical, canonical.toNumber(result), resources.get(fields));

// A request with no options, since the program has no function that makes any. It gets the request, and the future of how
// sending it went.
export const createRequest = http => (headers, hasContents, contents, trailers, _hasOptions, _options, result) => {
  let settle;
  const sent = new Promise(resolve => { settle = resolve; });
  const request = {
    contents: hasContents === 0 ? undefined : http.streams.take(contents),
    headers: takeResource(http, headers),
    method: { tag: "get" },
    settle,
    trailers: http.futures.take(trailers),
  };
  const address = http.canonical.toNumber(result);
  const view = http.canonical.view();
  view.setInt32(address, http.resources.acquire(request), true);
  view.setInt32(address + 4, http.futures.give(sent), true);
};

const setVariant = (names, pattern, key) => ({ canonical, resources }) => (request, index, address, length) => {
  const value = { tag: names[index] };
  if (value.tag === "other") {
    value.val = readText(canonical, canonical.toNumber(address), canonical.toNumber(length));
    if (!pattern.test(value.val)) return refused;
  }
  resources.get(request)[key] = value;
  return accepted;
};

export const setMethod = /* @__PURE__ */ setVariant(methods, tokenPattern, "method");
const setGivenScheme = /* @__PURE__ */ setVariant(schemes, schemePattern, "scheme");

export const setScheme = http => {
  const set = setGivenScheme(http);
  return (request, given, index, address, length) => {
    if (given !== 0) return set(request, index, address, length);
    http.resources.get(request).scheme = undefined;
    return accepted;
  };
};

const setText = (pattern, key) => ({ canonical, resources }) => (request, given, address, length) => {
  const value = given === 0 ? undefined : readText(canonical, canonical.toNumber(address), canonical.toNumber(length));
  if (value !== undefined && !pattern.test(value)) return refused;
  resources.get(request)[key] = value;
  return accepted;
};

export const setAuthority = /* @__PURE__ */ setText(authorityPattern, "authority");
export const setPathWithQuery = /* @__PURE__ */ setText(pathPattern, "pathWithQuery");

export const getStatusCode = ({ resources }) => response => resources.get(response).status;

export const getHeaders = ({ resources }) => response => resources.acquire(resources.get(response).headers);

// The program gets the body, and the future of its trailers. How its reading went, which it tells through the future it
// gives, changes nothing here.
export const consumeResponse = http => (response, read, result) => {
  const { body, trailers } = takeResource(http, response);
  http.futures.take(read);
  const address = http.canonical.toNumber(result);
  const view = http.canonical.view();
  view.setInt32(address, http.streams.give(body), true);
  view.setInt32(address + 4, http.futures.give(trailers), true);
};

// The two kinds of futures the program holds: of trailers, and of how sending or reading went.
export const readFuture = write => ({ canonical, futures }) => (future, address) =>
  futures.read(future, value => write(canonical, canonical.toNumber(address), value));

export const readTrailersFuture = /* @__PURE__ */ readFuture(writeTrailers);
export const readOutcomeFuture = /* @__PURE__ */ readFuture(writeOutcome);
export const writeTrailersFuture = ({ canonical, futures }) => (future, address) =>
  futures.write(future, readTrailers(canonical, canonical.toNumber(address)));
export const writeOutcomeFuture = ({ futures }) => future => futures.write(future, undefined);
