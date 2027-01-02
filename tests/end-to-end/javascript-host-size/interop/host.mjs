// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

const stored = new Map();
export const method = request => request.method;
export const url = request => request.url;
export const path = request => new URL(request.url).pathname;
export const query = (request, name) => new URL(request.url).searchParams.get(name);
export const header = (request, name) => request.headers.get(name);
export const bodyText = request => request.text();
export const bodyObject = async request => ({ bytes: new Uint8Array(await request.arrayBuffer()) });
export const take = body => body.bytes;
export const text = (body, status) => new Response(body, { status });
export const bytes = (body, status) => new Response(body, { status });
export const setHeader = (response, name, value) => { response.headers.set(name, value); };
export const read = async key => stored.get(key) ?? null;
export const write = async (key, value) => { stored.set(key, value); };
export const remove = async key => { stored.delete(key); };
export const setting = () => null;
export const isEmpty = value => value === null;
export const now = () => 1000;
export const sum = values => values.reduce((total, value) => total + value, 0);
export const begin = request => ({ request });
export const end = () => {};
