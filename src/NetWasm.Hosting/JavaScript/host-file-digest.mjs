// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Downloads a published file and checks its digest here, for a host whose fetch does not: Node.js reads files from disk, and
// a development server may answer with the file of another build.

import { assertDownloaded, createOtherBuildError } from "./host-file-errors.mjs";

export const createDigestDownload = digest => fetch => async function download({ name, sha256, url }) {
  const response = await fetch(url);
  assertDownloaded(name, response);
  const bytes = new Uint8Array(await response.arrayBuffer());
  if (hexadecimal(await digest("SHA-256", bytes)) !== sha256) throw createOtherBuildError(name);
  return bytes;
};

function hexadecimal(buffer) {
  return [...new Uint8Array(buffer)].map(byte => byte.toString(16).padStart(2, "0")).join("");
}
