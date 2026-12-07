// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The islands as pieces of one build (published as islands-host.mjs). The first island that needs the program opens
// it, once; every island then runs in that one instance, with one runtime, one memory and one collector. The search
// island sets the filter in C#, and the table island reads it there: the page passes nothing between them.

let opened;
const program = () => opened ??= import("./browser/IslandsSample.mjs").then(module => module.open());

const exportNames = { table: "MountTable", search: "MountSearch", form: "MountForm" };

export function createIslandsHost() {
  let tableMounted = false;
  return Object.freeze({
    async kind() {
      return (await program()).IsSplit() ? "one build, split" : "one build, unsplit";
    },
    async mount(island, elementId) {
      const app = await program();
      const html = await app[exportNames[island]](elementId);
      if (island === "table") tableMounted = true;
      return html;
    },
    async preload(island) {
      await (await program()).Preload(`island-${island}`);
    },
    // The search island's results, and the table island's rows for the filter it set, if the table is mounted.
    async search(query) {
      const app = await program();
      const results = await app.Search(query);
      return { results, table: tableMounted ? await app.RefreshTable() : null };
    },
    async submit(email, product, quantity) {
      return (await program()).SubmitOrder(email, product, quantity);
    },
  });
}
