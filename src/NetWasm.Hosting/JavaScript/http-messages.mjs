// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The requests and responses of wasi:http/types, for an app that sends C#'s requests itself. A body is a stream, and the
// trailers after it a promise of a result.

import { Fields, frozenCopy } from "./http-fields.mjs";
import { authorityPattern, pathPattern, refuse, schemePattern, tokenPattern } from "./http-syntax.mjs";

export { Fields };

const methodNames = ["get", "head", "post", "put", "delete", "connect", "options", "trace", "patch"];
const schemeNames = ["HTTP", "HTTPS"];

// A variant of names and `other`, whose text follows a pattern.
function checkedVariant(value, names, pattern, what) {
  const { tag, val } = value;
  if (!(tag === "other" ? pattern.test(val) : names.includes(tag))) refuse(`${JSON.stringify(value)} is not ${what}`);
  return Object.freeze({ ...value });
}

function checkedText(value, pattern, what) {
  if (value !== undefined && !pattern.test(value)) refuse(`"${value}" is not ${what}`);
  return value;
}

async function* noBody() {}

// The body and trailers of a message, which its reader takes once. `sent` tells the one who made it how that went.
class Contents {
  #body;
  #trailers;
  #settle;
  #taken = false;

  constructor(body, trailers) {
    this.#body = body;
    this.#trailers = trailers;
    this.sent = new Promise(resolve => { this.#settle = resolve; });
  }

  take(result) {
    if (this.#taken) throw new TypeError("the body was taken already");
    this.#taken = true;
    this.#settle(result);
    return [this.#body ?? noBody(), this.#trailers];
  }
}

export class Request {
  #authority;
  #contents;
  #headers;
  #method = Object.freeze({ tag: "get" });
  #options;
  #pathWithQuery;
  #scheme;

  constructor(headers, contents, options) {
    this.#headers = frozenCopy(headers);
    this.#contents = contents;
    this.#options = options;
  }

  static new(headers, contents, trailers, options) {
    const held = new Contents(contents, trailers);
    return [new Request(headers, held, options), held.sent];
  }

  static consumeBody(request, result) { return request.#contents.take(result); }

  getMethod() { return this.#method; }

  setMethod(method) { this.#method = checkedVariant(method, methodNames, tokenPattern, "a method"); }

  getPathWithQuery() { return this.#pathWithQuery; }

  setPathWithQuery(path) { this.#pathWithQuery = checkedText(path, pathPattern, "a path"); }

  getScheme() { return this.#scheme; }

  setScheme(scheme) {
    this.#scheme = scheme === undefined ? undefined : checkedVariant(scheme, schemeNames, schemePattern, "a scheme");
  }

  getAuthority() { return this.#authority; }

  setAuthority(authority) { this.#authority = checkedText(authority, authorityPattern, "an authority"); }

  getOptions() { return this.#options; }

  getHeaders() { return frozenCopy(this.#headers); }
}

export class Response {
  #contents;
  #headers;
  #statusCode = 200;

  constructor(headers, contents) {
    this.#headers = frozenCopy(headers);
    this.#contents = contents;
  }

  static new(headers, contents, trailers) {
    const held = new Contents(contents, trailers);
    return [new Response(headers, held), held.sent];
  }

  static consumeBody(response, result) { return response.#contents.take(result); }

  getStatusCode() { return this.#statusCode; }

  setStatusCode(statusCode) {
    if (!Number.isInteger(statusCode) || statusCode < 100 || statusCode > 599) refuse(`${statusCode} is not a status code`);
    this.#statusCode = statusCode;
  }

  getHeaders() { return frozenCopy(this.#headers); }
}
