// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { NetWasmHostError } from "./managed-errors.mjs";

export function assertDownloaded(name, response) {
  if (!response.ok) throw new NetWasmHostError(`${name} could not be downloaded (HTTP status ${response.status})`);
}

export const createOtherBuildError = (name, options) =>
  new NetWasmHostError(`${name} is not the file this build published. Deploy all the files of one build, and `
    + "check that the server or browser did not keep an old copy.", options);
