// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The Component Model's waitable sets, in a generated host whose program can wait. What the program waits for, such as a
// subtask, joins a set, and the event loop takes the set's events.

const noEvent = Object.freeze([0, 0, 0]);

// A waitable is an object with `abandon`, which ends what it has in progress without an event.
export function createWaitables(canonical) {
  const sets = new Map();
  const waitables = new Map();
  let nextHandle = 1;
  // The event loop's, which exists before the program runs.
  let arrived;

  const find = (table, handle) => {
    const entry = table.get(handle);
    if (entry === undefined) throw new WebAssembly.RuntimeError(`invalid Component Model handle ${handle}`);
    return entry;
  };
  const leave = waitable => {
    waitable.set?.members.delete(waitable);
    waitable.set?.ready.delete(waitable);
    waitable.set = undefined;
  };
  // A set keeps its members with an event apart, so taking one costs the same however many wait.
  const take = handle => {
    const { ready } = find(sets, handle);
    const [waitable] = ready;
    if (waitable === undefined) return undefined;
    ready.delete(waitable);
    const { event } = waitable;
    waitable.event = undefined;
    return event;
  };

  return Object.freeze({
    add(waitable) {
      waitable.handle = nextHandle++;
      waitables.set(waitable.handle, waitable);
      return waitable.handle;
    },
    find: handle => find(waitables, handle),
    remove(waitable) {
      leave(waitable);
      waitables.delete(waitable.handle);
    },
    // Called from outside the program, so its loop may take the event at once.
    raise(waitable, code, payload) {
      waitable.event = [code, waitable.handle, payload];
      waitable.set?.ready.add(waitable);
      arrived();
    },
    take,
    // What a finished copy's event says, which the program has not taken, or undefined for none. There is no event then.
    recall(waitable) {
      const { event } = waitable;
      waitable.event = undefined;
      waitable.set?.ready.delete(waitable);
      return event?.[2];
    },
    // `listener` hears of each event raised.
    observe(listener) { arrived = listener; },
    createSet() {
      sets.set(nextHandle, { members: new Set(), ready: new Set() });
      return nextHandle++;
    },
    // Set 0 is none.
    join(handle, setHandle) {
      const waitable = find(waitables, handle);
      const set = setHandle === 0 ? undefined : find(sets, setHandle);
      leave(waitable);
      waitable.set = set;
      set?.members.add(waitable);
      if (waitable.event !== undefined) set?.ready.add(waitable);
    },
    // JavaScript cannot suspend the program, so a wait for something unfinished reports no event, which makes the
    // program's synchronous call throw PlatformNotSupportedException. What it waited for ends with the wait.
    waitInPlace(setHandle, result) {
      const event = take(setHandle);
      if (event === undefined) for (const waitable of find(sets, setHandle).members) waitable.abandon();
      const [code, handle, payload] = event ?? noEvent;
      const address = canonical.toNumber(result);
      const view = canonical.view();
      view.setUint32(address, handle, true);
      view.setUint32(address + 4, payload, true);
      return code;
    },
    close() {
      for (const waitable of waitables.values()) waitable.abandon();
      waitables.clear();
      sets.clear();
    },
  });
}
