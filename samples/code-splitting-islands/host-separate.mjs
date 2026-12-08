// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The islands as three separately built applications (published as islands-host.mjs by publish.mjs). Each island
// opens its own application the first time it is needed, with its own runtime, CoreLib, memory and collector. The
// islands share nothing, so the page passes the search island's query to the table island itself.

const opened = {};
const names = { table: "IslandTable", search: "IslandSearch", form: "IslandForm" };
const application = island =>
  opened[island] ??= import(`./${island}/browser/${names[island]}.mjs`).then(module => module.open());

const exportNames = { table: "MountTable", search: "MountSearch", form: "MountForm" };

export function createIslandsHost() {
  let tableMounted = false;
  return Object.freeze({
    async kind() {
      return "three separate builds";
    },
    async mount(island, elementId) {
      const app = await application(island);
      const html = await app[exportNames[island]](elementId);
      if (island === "table") tableMounted = true;
      return html;
    },
    async preload(island) {
      await application(island);
    },
    async search(query) {
      const results = await (await application("search")).Search(query);
      if (!tableMounted) return { results, table: null };
      const table = await application("table");
      table.SetFilter(query);
      return { results, table: await table.RefreshTable() };
    },
    async submit(email, product, quantity) {
      return (await application("form")).SubmitOrder(email, product, quantity);
    },
  });
}
