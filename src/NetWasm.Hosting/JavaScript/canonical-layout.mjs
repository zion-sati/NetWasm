// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// How the canonical ABI lays out a value in the program's memory. A layout gives, for a pointer size, the value's alignment
// and size, and what writes it.

const alignUp = (offset, align) => Math.ceil(offset / align) * align;

const number = (size, setter) => () => ({
  align: size,
  size,
  write: (canonical, address, value) => canonical.view()[setter](address, value, true),
});

export const u8 = /* @__PURE__ */ number(1, "setUint8");
export const u16 = /* @__PURE__ */ number(2, "setUint16");
export const u32 = /* @__PURE__ */ number(4, "setUint32");
export const u64 = /* @__PURE__ */ number(8, "setBigUint64");

export const string = pointerSize => ({
  align: pointerSize,
  size: pointerSize * 2,
  write: (canonical, address, value) => canonical.writeString(address, value),
});

export const option = layout => pointerSize => {
  const { align, size, write } = layout(pointerSize);
  return {
    align,
    size: align + size,
    write(canonical, address, value) {
      canonical.view().setUint8(address, value === undefined ? 0 : 1);
      if (value !== undefined) write(canonical, address + align, value);
    },
  };
};

// `fields` are the names and layouts, in the order the interface declares them.
export const record = fields => pointerSize => {
  let end = 0;
  const placed = fields.map(([name, layout]) => {
    const { align, size, write } = layout(pointerSize);
    const offset = alignUp(end, align);
    end = offset + size;
    return { align, name, offset, write };
  });
  const align = Math.max(...placed.map(field => field.align));
  return {
    align,
    size: alignUp(end, align),
    write: (canonical, address, value) =>
      placed.forEach(({ name, offset, write }) => write(canonical, address + offset, value[name])),
  };
};
