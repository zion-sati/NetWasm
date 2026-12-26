// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// wasi:cli/environment for a generated host.

// `variables` holds { name, value }.
export const getEnvironment = (canonical, variables) => result => {
  const { pointerSize } = canonical;
  canonical.writeList(canonical.toNumber(result), variables, pointerSize * 4, (address, { name, value }) => {
    canonical.writeString(address, name);
    canonical.writeString(address + pointerSize * 2, value);
  });
};

export const getArguments = (canonical, values) => result => {
  canonical.writeList(canonical.toNumber(result), values, canonical.pointerSize * 2, canonical.writeString);
};

// The directory the program starts in, which no generated host has: a program's relative paths start at the root.
export const getNoDirectory = canonical => result => canonical.view().setUint8(canonical.toNumber(result), 0);
