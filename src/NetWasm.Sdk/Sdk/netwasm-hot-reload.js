// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The development server puts this script first in every page and module worker it serves. It gives each edit to the
// programs that run there: a hot-reload build's module says which build it is, and a patch which build it is for. A
// page listens to the server and tells its workers, since a browser allows few connections to one server. Whatever
// cannot take an edit has the page reload.
(() => {
  const patchImports = "netwasm.hotreload";
  const buildSection = "netwasm.hotreload.build";
  // Has the program's update handlers run, if it has any.
  const updated = "netwasm.hotreload.updated";
  const inPage = typeof document !== "undefined";
  const channel = new BroadcastChannel("netwasm-hot-reload");
  const { instantiate, instantiateStreaming } = WebAssembly;
  // The programs that run here, each with its build and its instance, which its page may drop.
  let programs = [];
  // The newest build of each program an edit has changed.
  const newest = new Map();
  let anyStarted = false;
  let lastChange = 0;
  let applied = Promise.resolve();

  const readBuild = module => {
    const [content] = WebAssembly.Module.customSections(module, buildSection);
    return content === undefined ? null : JSON.parse(new TextDecoder().decode(content));
  };

  const reload = reason => {
    if (!inPage) {
      channel.postMessage({ reload: reason });
      return;
    }
    console.info(`NetWasm reloads the page: ${reason}`);
    location.reload();
  };

  // A hot-reload build can import more than an ordinary one, and an app's own host may lack it: the browser's error would
  // name one import and no cause.
  const nameMissing = (module, imports) => {
    if (!(module instanceof WebAssembly.Module)) return;
    const build = readBuild(module);
    if (build === null) return;
    const missing = WebAssembly.Module.imports(module).filter(needed => imports?.[needed.module]?.[needed.name] === undefined);
    if (missing.length === 0) return;
    console.error(`NetWasm: the app's host does not supply what the hot-reload build of ${build.program} imports: ` +
      `${missing.map(needed => `${needed.module} ${needed.name}`).join(", ")}. ` +
      "Supply it, or set the NetWasmHotReload property to false.");
  };

  const observe = (module, instance) => {
    const build = readBuild(module);
    if (build === null) return;
    anyStarted = true;
    if (!inPage) channel.postMessage({ started: true });
    programs.push({ name: build.program, build: build.build, instance: new WeakRef(instance) });
    // Its files were read before an edit, and it started after it.
    if ((newest.get(build.program) ?? build.build) !== build.build) reload(`${build.program} started from an older build`);
  };

  const observed = start => async (source, ...rest) => {
    nameMissing(source, rest[0]);
    const result = await start(source, ...rest);
    if (result.instance === undefined) observe(source, result);
    else observe(result.module, result.instance);
    return result;
  };
  WebAssembly.instantiate = observed(instantiate);
  WebAssembly.instantiateStreaming = observed(instantiateStreaming);
  WebAssembly.Instance = new Proxy(WebAssembly.Instance, {
    construct(target, values, constructor) {
      nameMissing(...values);
      const instance = Reflect.construct(target, values, constructor);
      observe(values[0], instance);
      return instance;
    },
  });

  const apply = async url => {
    const patch = await WebAssembly.compile(await (await fetch(url)).arrayBuffer());
    const { program: name, build, from } = readBuild(patch);
    newest.set(name, build);
    programs = programs.filter(program => program.instance.deref() !== undefined);
    for (const program of programs) {
      if (program.name !== name || program.build === build) continue;
      if (program.build !== from) throw new Error(`${name} is not at the build the edit was made to`);
      const { exports } = program.instance.deref();
      await instantiate(patch, { [patchImports]: exports });
      program.build = build;
      exports[updated]?.();
    }
  };

  // One change at a time, in order; the tabs of one site each tell every worker, so a change can arrive twice.
  const change = ({ id, patches }) => {
    if (id <= lastChange) return;
    lastChange = id;
    applied = applied.then(async () => {
      for (const patch of patches) await apply(patch);
    }).catch(error => reload(error.message));
  };

  if (!inPage) {
    channel.onmessage = ({ data }) => {
      if (data.patches !== undefined) change(data);
    };
    return;
  }
  channel.onmessage = ({ data }) => {
    if (data.started) anyStarted = true;
    if (data.reload !== undefined) reload(data.reload);
  };
  const events = new EventSource("/_netwasm/events" + new URL(document.currentScript.src).search);
  events.addEventListener("reload", () => location.reload());
  events.addEventListener("patch", ({ data, lastEventId }) => {
    // A page still starting may hold files of both builds.
    if (!anyStarted) {
      reload("the program had not started before the edit");
      return;
    }
    const patches = { id: Number(lastEventId), patches: JSON.parse(data) };
    channel.postMessage(patches);
    change(patches);
  });
})();
