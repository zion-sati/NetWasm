// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The fields of wasi:http/types, for an app that sends C#'s requests itself. A method returns its value, or throws an
// error whose payload is a header-error, as the Component Model's JavaScript bindings have it. No name is forbidden: the app
// is the one that sends them.

import { refuse, tokenPattern } from "./http-syntax.mjs";

const refuseField = (message, tag) => refuse(message, { tag });

function checkedName(name) {
  if (!tokenPattern.test(name)) refuseField(`"${name}" is not the name of a field`, "invalid-syntax");
  return name;
}

function checkedValue(value) {
  if (!(value instanceof Uint8Array)) throw new TypeError("a field's value must be a Uint8Array");
  if (value.some(byte => byte === 0x0a || byte === 0x0d || byte === 0)) {
    refuseField("a field's value has a line break or a NUL", "invalid-syntax");
  }
  return value.slice();
}

const isNamed = name => {
  const lower = name.toLowerCase();
  return ([other]) => other.toLowerCase() === lower;
};

let freeze;

export class Fields {
  #entries = [];
  #immutable = false;

  static {
    freeze = fields => {
      fields.#immutable = true;
      return fields;
    };
  }

  static fromList(entries) {
    const fields = new Fields();
    for (const [name, value] of entries) fields.append(name, value);
    return fields;
  }

  #requireMutable() {
    if (this.#immutable) refuseField("the fields of a request or a response cannot be changed", "immutable");
  }

  get(name) { return this.#entries.filter(isNamed(name)).map(([, value]) => value.slice()); }

  has(name) { return this.#entries.some(isNamed(name)); }

  set(name, values) {
    this.#requireMutable();
    const added = values.map(value => [checkedName(name), checkedValue(value)]);
    this.delete(name);
    this.#entries.push(...added);
  }

  delete(name) { this.getAndDelete(name); }

  getAndDelete(name) {
    this.#requireMutable();
    const removed = this.get(checkedName(name));
    const named = isNamed(name);
    this.#entries = this.#entries.filter(entry => !named(entry));
    return removed;
  }

  append(name, value) {
    this.#requireMutable();
    this.#entries.push([checkedName(name), checkedValue(value)]);
  }

  copyAll() { return this.#entries.map(([name, value]) => [name, value.slice()]); }

  clone() { return Fields.fromList(this.#entries); }
}

// What a request or a response holds and gives: a copy nobody changes.
export const frozenCopy = fields => freeze(fields.clone());
