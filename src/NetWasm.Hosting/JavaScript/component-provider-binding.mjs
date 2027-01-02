// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The providers as a component's glue code reads them. It takes a provider's functions out of it and calls them alone, so
// each is called on its provider here. A provider may be any object, also an instance of a class.
export function bindComponentProviders(providers) {
  return Object.freeze(Object.fromEntries(Object.entries(providers).map(([module, provider]) =>
    [module, new Proxy(Object.create(null), { get: (_, name) => bind(provider[name], provider) })])));
}

// A resource's class stays itself: the component creates its objects, tests for them and calls its static functions.
function bind(member, provider) {
  if (typeof member !== "function" || isClass(member)) return member;
  return new Proxy(member, { apply: (call, _, given) => Reflect.apply(call, provider, given) });
}

function isClass(member) {
  return Object.getOwnPropertyDescriptor(member, "prototype")?.writable === false;
}
