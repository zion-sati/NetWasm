// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The development server puts this script first in every page of a site without hot reload, whose pages load again after a
// build that changed the site. It listens while the page is shown, since a browser allows few connections to one server:
// a page shown again names the version it was served with, and the server says whether that is an old one.
(() => {
  const address = "/_netwasm/events" + new URL(document.currentScript.src).search;
  let events;
  const follow = () => {
    events?.close();
    events = undefined;
    if (document.visibilityState !== "visible") return;
    events = new EventSource(address);
    events.addEventListener("reload", () => location.reload());
  };
  document.addEventListener("visibilitychange", follow);
  follow();
})();
