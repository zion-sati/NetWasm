// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import { exitWithCode } from "./host-wasi-exit.mjs";
import {
  bindRawCanonicalImportInstance,
  closeRawCanonicalImportBinding,
  createRawCanonicalImportBinding,
  readRawComponentModel,
} from "./raw-canonical-import-binding.mjs";

const exitInterface = "wasi:cli/exit@0.3.2";

// What a generated host's WASI imports are where they come from the program's raw adapter: every interface the adapter
// has, over the providers of the run.
export function createRawAdapterLink({ adapter, providers }) {
  let binding;
  return Object.freeze({
    createImports(host) {
      binding = createRawCanonicalImportBinding({ adapter, providers: endingWithHost(providers, host) });
      const componentModel = readRawComponentModel({ binding });
      host.closing.push(() => closeRawCanonicalImportBinding({ binding }));
      host.waits = {
        take: componentModel.take,
        // A call may raise an event in the middle of its work, so the program hears of it once that is done.
        observe: deliver => componentModel.observe(() => queueMicrotask(deliver), host.fail),
      };
      return { ...binding.imports, $root: componentModel.root };
    },
    bindInstance(instance) {
      bindRawCanonicalImportInstance({ binding, instance });
    },
  });
}

// The program's exit ends its instance, also when JavaScript that called it catches the error.
function endingWithHost(providers, host) {
  if (!Object.hasOwn(providers, exitInterface)) return providers;
  const exit = exitWithCode(host.halt);
  return { ...providers, [exitInterface]: { exit: status => exit(status?.tag === "err" ? 1 : 0), exitWithCode: exit } };
}
