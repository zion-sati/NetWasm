// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:http/client's send for a generated host, over fetch. The program goes on while the request is under way, and a call
// it cancels ends the request.

import { takeResource } from "./host-http-messages.mjs";
import { writeOutcome } from "./host-http-types.mjs";
import { err, errorCode, ok, sendOverFetch } from "./http-fetch.mjs";

// fetch sends no trailers, so a request may only have none.
async function trailerFailure(http, { trailers }) {
  const { succeeded, fields } = await trailers;
  if (!succeeded) return errorCode("internal-error", "the request trailers failed");
  if (fields === undefined || takeResource(http, fields).length === 0) return null;
  return errorCode("internal-error", "fetch cannot send request trailers");
}

export const send = http => (handle, result) => {
  const { canonical, resources } = http;
  const request = takeResource(http, handle);
  const controller = new AbortController();
  return http.subtasks.start(complete => {
    sendOverFetch(http.fetch, {
      ...request,
      hasContents: request.contents !== undefined,
      trailerFailure: () => trailerFailure(http, request),
    }, controller).then(outcome => {
      request.settle(outcome.tag === "ok" ? ok(undefined) : err(outcome.val));
      complete(() => writeOutcome(canonical, canonical.toNumber(result), outcome,
        (address, response) => canonical.view().setInt32(address, resources.acquire(response), true)));
    }).catch(http.fail);
    return () => controller.abort();
  });
};
