// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Every error-code of wasi:http/types, which an app that sends C#'s requests may report, with its value.

import { option, record, string, u16, u32, u64, u8 } from "./canonical-layout.mjs";
import { createOutcomes } from "./host-served-outcomes.mjs";

// Where the value of an error-code starts: the largest holds a u64.
const valueOffset = 8;

const fieldSize = record([["fieldName", option(string)], ["fieldSize", option(u32)]]);

// The cases, in the order the interface declares them.
const errorCodes = [
  ["DNS-timeout"],
  ["DNS-error", record([["rcode", option(string)], ["infoCode", option(u16)]])],
  ["destination-not-found"],
  ["destination-unavailable"],
  ["destination-IP-prohibited"],
  ["destination-IP-unroutable"],
  ["connection-refused"],
  ["connection-terminated"],
  ["connection-timeout"],
  ["connection-read-timeout"],
  ["connection-write-timeout"],
  ["connection-limit-reached"],
  ["TLS-protocol-error"],
  ["TLS-certificate-error"],
  ["TLS-alert-received", record([["alertId", option(u8)], ["alertMessage", option(string)]])],
  ["HTTP-request-denied"],
  ["HTTP-request-length-required"],
  ["HTTP-request-body-size", option(u64)],
  ["HTTP-request-method-invalid"],
  ["HTTP-request-URI-invalid"],
  ["HTTP-request-URI-too-long"],
  ["HTTP-request-header-section-size", option(u32)],
  ["HTTP-request-header-size", option(fieldSize)],
  ["HTTP-request-trailer-section-size", option(u32)],
  ["HTTP-request-trailer-size", fieldSize],
  ["HTTP-response-incomplete"],
  ["HTTP-response-header-section-size", option(u32)],
  ["HTTP-response-header-size", fieldSize],
  ["HTTP-response-body-size", option(u64)],
  ["HTTP-response-trailer-section-size", option(u32)],
  ["HTTP-response-trailer-size", fieldSize],
  ["HTTP-response-transfer-coding", option(string)],
  ["HTTP-response-content-coding", option(string)],
  ["HTTP-response-timeout"],
  ["HTTP-upgrade-failed"],
  ["HTTP-protocol-error"],
  ["loop-detected"],
  ["configuration-error"],
  ["internal-error", option(string)],
];

const indexOf = tag => errorCodes.findIndex(([name]) => name === tag);

export const httpOutcomes = createOutcomes("wasi:http/types", value => indexOf(value?.tag) !== -1);

export function writeErrorCode(canonical, address, { tag, val }) {
  const index = indexOf(tag);
  canonical.view().setUint8(address, index);
  errorCodes[index][1]?.(canonical.pointerSize).write(canonical, address + valueOffset, val);
}
