// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The functions the app imports. The build bundles this file into the host, so the cases reach `state` through the
// global object: a case points `nest` at its own session, and reads what `signals`, `errors` (standard
// error) and `callbackError` collected.
const state = globalThis.behaviorState ??= {};

export const resolve = async value => { await Promise.resolve(); return value + 10; };
export const resolveValue = value => Promise.resolve(value + 20);
export const reject = async value => { throw new Error(`host rejection ${value}`); };
export const never = () => new Promise(() => {});
export const signal = value => { state.signals.push(value); };
export const signalValue = async value => { state.signals.push(value); };
export const text = async value => value === null ? null : `${value}!`;
export const doubles = async values => values.length === 0 ? null : Float64Array.from(values, value => value * 1.5);
export const makeObject = async value => value < 0 ? null : { value: value * 10 };
export const valueOf = object => object.value;
export const describe = value => `${typeof value} ${value}`;
export const increment = value => value + 1;
export const apply = callback => callback(2.5);
export const same = value => value;
export const sameLater = async value => { await Promise.resolve(); return value; };
export const negate = values => { values.forEach((value, index) => { values[index] = -value; }); };
export const sum = values => values.reduce((total, value) => total + value, 0);
export async function negateLater(values) {
  await Promise.resolve();
  values.set(values.slice().map(value => -value));
  values.dispose();
  return values.isDisposed;
}
export const subtract = (left, right) => left - right;
export const reenter = depth => state.nest(depth);
export function call(callback) {
  state.callbackError = undefined;
  try { callback(); } catch (error) { state.callbackError = error; throw error; }
}
// A listener that calls its callback with what the case gives it, until C# ends it.
export function listen(callback) {
  state.listener = callback;
  return { dispose() { state.disposed++; } };
}
export const order = (values, compare) => Float64Array.from(values).sort(compare);
export function keep(fail, callback, none) {
  state.kept = callback;
  state.none = none;
  if (fail) throw new Error("not kept");
}
export async function keepLater(callback) {
  await Promise.resolve();
  state.kept = callback;
  return callback(Uint8Array.of(7, 8)).at(-1);
}
export const resolveOrReject = async value => {
  if (value < 0) throw new Error(`refused ${value}`);
  return value + 1;
};
