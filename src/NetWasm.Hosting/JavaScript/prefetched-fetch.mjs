// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A page's generated module starts fetching the deployment's startup files while the runtime's modules load, so
// they download in the same round trip. This fetch hands each of those responses out once, to the first request for
// its absolute URL, and fetches everything else itself. The loaders verify every file's digest as before.
// A request with an abort signal fetches itself, so aborting it behaves as it would without the prefetch.
export function createPrefetchedFetch({ fetch, responses }) {
  return function prefetchedFetch(input, init) {
    if (typeof input === "string" && init?.signal == null && responses.has(input)) {
      const response = responses.get(input);
      responses.delete(input);
      return response;
    }
    return fetch(input, init);
  };
}
