// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

export const numbers = (a, b, c, d, e) => a + Number(b) + c + d + Number(e);
export const text = value => value;
export const bytes = value => value;
export const doubles = values => Float64Array.from(values);
export const same = value => value;
export const call = callback => { callback(1); };
export const listen = callback => { callback("now"); return { dispose() {} }; };
export const later = async value => value;
export const doublesLater = async values => Float64Array.from(values);
