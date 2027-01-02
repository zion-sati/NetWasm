// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Downloads a published file and has the browser check its digest, which it does on a page served over plain HTTP too.

import { assertDownloaded, createOtherBuildError } from "./host-file-errors.mjs";

export const createIntegrityDownload = fetch => async function download({ name, sha256, url }) {
  const read = async () => new Uint8Array(await (await fetch(url, { integrity: integrityOf(sha256) })).arrayBuffer());
  try {
    return await read();
  } catch {
    // The browser gives one error for a file it could not get, one the server does not have and one of another build.
    // Asking without the digest tells them apart. What that brings is not checked, so it is never used.
    assertDownloaded(name, await fetch(url));
    // The server has the file now: either it is another build's, or the connection failed for a moment.
    return read().catch(cause => { throw createOtherBuildError(name, { cause }); });
  }
};

// The digest as the integrity option takes it: in base64, where the build's list has hexadecimal digits.
const integrityOf = sha256 =>
  `sha256-${btoa(sha256.replace(/../gu, digits => String.fromCharCode(Number.parseInt(digits, 16))))}`;
