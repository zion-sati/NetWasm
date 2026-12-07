// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// For measure.mjs only (?bench=...): records every WebAssembly instance and memory the page makes, so the page can
// report how many NetWasm bases (runtime instances, each with its own linear memory) it runs and how much linear
// memory they hold together. A piece imports its main module's memory, so it adds an instance but no memory. Linear
// memory only grows, so its size once every island has run is its peak. Without ?bench this does nothing.

if (new URLSearchParams(location.search).has("bench")) {
  const memories = new Set();
  let instances = 0;
  const record = instance => {
    instances++;
    for (const value of Object.values(instance.exports)) {
      if (value instanceof WebAssembly.Memory) memories.add(value);
    }
  };
  const instantiate = WebAssembly.instantiate;
  WebAssembly.instantiate = async function (...args) {
    const result = await instantiate.apply(this, args);
    record(result instanceof WebAssembly.Instance ? result : result.instance);
    return result;
  };
  if (WebAssembly.instantiateStreaming) {
    const streaming = WebAssembly.instantiateStreaming;
    WebAssembly.instantiateStreaming = async function (...args) {
      const result = await streaming.apply(this, args);
      record(result.instance);
      return result;
    };
  }
  WebAssembly.Instance = new Proxy(WebAssembly.Instance, {
    construct(target, args, newTarget) {
      const instance = Reflect.construct(target, args, newTarget);
      record(instance);
      return instance;
    },
  });
  WebAssembly.Memory = new Proxy(WebAssembly.Memory, {
    construct(target, args, newTarget) {
      const memory = Reflect.construct(target, args, newTarget);
      memories.add(memory);
      return memory;
    },
  });
  globalThis.netwasmBenchProbe = Object.freeze({
    instances: () => instances,
    memories: () => memories.size,
    memoryBytes: () => [...memories].reduce((total, memory) => total + memory.buffer.byteLength, 0),
  });
}
