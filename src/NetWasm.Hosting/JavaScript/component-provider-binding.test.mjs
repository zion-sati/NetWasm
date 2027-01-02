// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { bindComponentProviders } from "./component-provider-binding.mjs";

test("a provider that is an instance of a class keeps its prototype's methods and getters, and its own this", () => {
  class Base {
    #names = ["first"];
    get version() { return this.#names.length; }
    get add() { return function add(name) { return this.#names.push(name); }; }
    list() { return this.#names.join(); }
  }
  class Items extends Base {
    own = () => "own";
    find(index) { return this.list().split(",")[index]; }
  }

  // As the glue code reads them: taken out of the provider and called alone.
  const { add, find, list, missing, own, version } = bindComponentProviders({ "app:data/items": new Items() })["app:data/items"];

  assert.equal(add("second"), 2);
  assert.equal(find(1), "second");
  assert.equal(list(), "first,second");
  assert.equal(own(), "own");
  assert.equal(version, 1);
  assert.equal(missing, undefined);
});

test("a resource's class stays the provider's own", () => {
  class Item {
    static #made = 0;
    static make() { this.#made++; return new this(); }
    static get made() { return this.#made; }
  }
  const provider = Object.freeze({ Item });
  const bound = bindComponentProviders({ "app:data/items": provider })["app:data/items"];

  assert.equal(bound.Item, Item);
  assert.equal(bound.Item.make() instanceof Item, true);
  assert.equal(Item.made, 1);
});

test("a resource that a constructor function makes can be created and tested for", () => {
  function Item(first) { this.first = first; }
  Item.prototype.get = function get() { return this.first; };
  const bound = bindComponentProviders({ "app:data/items": { Item } })["app:data/items"];

  assert.equal(new bound.Item(5).get(), 5);
  assert.equal(new Item(5) instanceof bound.Item, true);
  assert.equal(Object.create(bound.Item.prototype) instanceof Item, true);
});

test("a module's namespace gives its functions", async () => {
  const namespace = await import("data:text/javascript,export const twice = value => value * 2; export let count = 3;");
  const bound = bindComponentProviders({ "app:data/items": namespace })["app:data/items"];

  assert.equal(bound.twice(21), 42);
  assert.equal(bound.count, 3);
});
