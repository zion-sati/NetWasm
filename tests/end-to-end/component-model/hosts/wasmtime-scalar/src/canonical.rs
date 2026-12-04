use netwasm_wasmtime_scalar_host::{engine, load, wasi_linker};
use std::{env, path::PathBuf};
use wasmtime::{
    Error, Result, Store,
    component::{HasSelf, ResourceTable, bindgen},
};
use wasmtime_wasi::{WasiCtx, WasiCtxView, WasiView};

bindgen!({
    path: "../../../../NetWasm.Compiler.Tests/Fixtures/composite-component.wit",
    world: "test-canonical",
    exports: { default: async },
});

use exports::netwasm::test_canonical::host::{
    Choice as ExportChoice, Item as ExportItem, Mode as ExportMode,
    Permissions as ExportPermissions, ScalarValues as ExportScalarValues,
    WidePermissions as ExportWidePermissions,
};
use netwasm::test_canonical::host::{
    Choice, Item, Mode, Permissions, ScalarValues, WidePermissions,
};

struct HostState {
    calls: u32,
    table: ResourceTable,
    wasi: WasiCtx,
}

impl WasiView for HostState {
    fn ctx(&mut self) -> WasiCtxView<'_> {
        WasiCtxView {
            ctx: &mut self.wasi,
            table: &mut self.table,
        }
    }
}

impl netwasm::test_canonical::host::Host for HostState {
    fn boundary_probes(&mut self) -> u32 {
        0
    }

    // The next mode when the caller may write, so both directions are checked.
    fn select(&mut self, mode: Mode, permissions: Permissions) -> Mode {
        self.calls += 1;
        match (mode, permissions.contains(Permissions::WRITE)) {
            (Mode::First, true) => Mode::Second,
            (Mode::Second, true) => Mode::Third,
            _ => Mode::First,
        }
    }

    fn widen(&mut self, value: WidePermissions) -> WidePermissions {
        self.calls += 1;
        value | WidePermissions::P15 | WidePermissions::P31
    }

    fn round_trip_scalars(&mut self, value: ScalarValues) -> ScalarValues {
        self.calls += 1;
        if value.boolean
            && value.signed8 == i8::MIN
            && value.unsigned8 == u8::MAX
            && value.signed16 == i16::MIN
            && value.unsigned16 == u16::MAX
            && value.signed32 == i32::MIN
            && value.unsigned32 == u32::MAX
            && value.signed64 == i64::MIN
            && value.unsigned64 == u64::MAX
            && value.float32.to_bits() == (-0.0f32).to_bits()
            && value.float64.to_bits() == 12345.5f64.to_bits()
            && value.character == '𐐷'
            && value.text == "scalar Ω 😀\0tail"
            && value.mode == Mode::Third
            && value.wide.contains(WidePermissions::P00)
            && value.wide.contains(WidePermissions::P31)
        {
            value
        } else {
            ScalarValues {
                text: "host-scalar-mismatch".to_owned(),
                ..value
            }
        }
    }

    fn transform(
        &mut self,
        values: Vec<Item>,
        selected: Option<Choice>,
        permissions: Permissions,
    ) -> std::result::Result<(u32, String), String> {
        self.calls += 1;
        if values.len() != 2
            || values[0].name != "alpha Ω"
            || values[0].count != 7
            || values[1].name != "emoji 😀\0tail"
            || values[1].count != 11
            || !permissions.contains(Permissions::READ)
        {
            return Err("host-input-mismatch".to_owned());
        }

        match selected {
            None => Ok((18, "host-none Ω 😀".to_owned())),
            Some(Choice::None) => Ok((19, "host-choice-none".to_owned())),
            Some(Choice::Item(item)) if item.name == "selected" && item.count == 5 => {
                Ok((23, "host-item Ω 😀".to_owned()))
            }
            Some(Choice::Ratio(value)) if value.to_bits() == (-3.5f64).to_bits() => {
                Err("host-ratio-error".to_owned())
            }
            _ => Err("host-choice-mismatch".to_owned()),
        }
    }
}

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let component_path = PathBuf::from(
        arguments
            .next()
            .ok_or_else(|| Error::msg("usage: netwasm-wasmtime-canonical-host <component>"))?,
    );
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let mut linker = wasi_linker(&engine)?;
    netwasm::test_canonical::host::add_to_linker::<HostState, HasSelf<HostState>>(
        &mut linker,
        |state| state,
    )?;
    let mut store = Store::new(
        &engine,
        HostState {
            calls: 0,
            table: ResourceTable::new(),
            wasi: WasiCtx::builder().build(),
        },
    );
    let bindings = TestCanonical::instantiate_async(&mut store, &component, &linker).await?;
    let host = bindings.netwasm_test_canonical_host();
    let probes = host.call_boundary_probes(&mut store).await?;
    if probes != 8191 {
        return Err(Error::msg(format!("boundary probes returned 0x{probes:x}")));
    }
    let scalar = ExportScalarValues {
        boolean: true,
        signed8: i8::MIN,
        unsigned8: u8::MAX,
        signed16: i16::MIN,
        unsigned16: u16::MAX,
        signed32: i32::MIN,
        unsigned32: u32::MAX,
        signed64: i64::MIN,
        unsigned64: u64::MAX,
        float32: -0.0,
        float64: 12345.5,
        character: '𐐷',
        text: "scalar Ω 😀\0tail".to_owned(),
        mode: ExportMode::Third,
        wide: ExportWidePermissions::P00 | ExportWidePermissions::P31,
    };
    let scalar_result = host.call_round_trip_scalars(&mut store, &scalar).await?;
    if scalar_result.boolean != scalar.boolean
        || scalar_result.signed8 != scalar.signed8
        || scalar_result.unsigned8 != scalar.unsigned8
        || scalar_result.signed16 != scalar.signed16
        || scalar_result.unsigned16 != scalar.unsigned16
        || scalar_result.signed32 != scalar.signed32
        || scalar_result.unsigned32 != scalar.unsigned32
        || scalar_result.signed64 != scalar.signed64
        || scalar_result.unsigned64 != scalar.unsigned64
        || scalar_result.float32.to_bits() != scalar.float32.to_bits()
        || scalar_result.float64.to_bits() != scalar.float64.to_bits()
        || scalar_result.character != scalar.character
        || scalar_result.text != scalar.text
        || scalar_result.mode != scalar.mode
        || !scalar_result.wide.contains(ExportWidePermissions::P00)
        || !scalar_result.wide.contains(ExportWidePermissions::P31)
        || scalar_result.wide.contains(ExportWidePermissions::P01)
    {
        return Err(Error::msg(format!(
            "unexpected scalar result: {scalar_result:?}"
        )));
    }
    let values = [
        ExportItem {
            name: "alpha Ω".to_owned(),
            count: 7,
        },
        ExportItem {
            name: "emoji 😀\0tail".to_owned(),
            count: 11,
        },
    ];

    let result = host.call_transform(
        &mut store,
        &values,
        Some(&ExportChoice::Item(ExportItem {
            name: "selected".to_owned(),
            count: 5,
        })),
        ExportPermissions::READ | ExportPermissions::EXECUTE,
    ).await?;
    if result != Ok((24, "host-item Ω 😀".to_owned())) {
        return Err(Error::msg(format!("unexpected item result: {result:?}")));
    }

    let result = host.call_transform(
        &mut store,
        &values,
        Some(&ExportChoice::Ratio(-3.5)),
        ExportPermissions::READ,
    ).await?;
    if result != Err("host-ratio-error".to_owned()) {
        return Err(Error::msg(format!("unexpected ratio result: {result:?}")));
    }

    let result = host.call_transform(
        &mut store,
        &values,
        None,
        ExportPermissions::READ | ExportPermissions::WRITE,
    ).await?;
    if result != Ok((19, "host-none Ω 😀".to_owned())) {
        return Err(Error::msg(format!("unexpected option result: {result:?}")));
    }
    let mode = host.call_select(
        &mut store,
        ExportMode::Second,
        ExportPermissions::WRITE | ExportPermissions::EXECUTE,
    ).await?;
    if mode != ExportMode::Third {
        return Err(Error::msg(format!("unexpected select result: {mode:?}")));
    }
    let mode = host.call_select(&mut store, ExportMode::Second, ExportPermissions::READ).await?;
    if mode != ExportMode::First {
        return Err(Error::msg(format!("unexpected select result: {mode:?}")));
    }
    let wide = host.call_widen(&mut store, ExportWidePermissions::P00).await?;
    if wide != ExportWidePermissions::P00 | ExportWidePermissions::P15 | ExportWidePermissions::P31 {
        return Err(Error::msg(format!("unexpected widen result: {wide:?}")));
    }
    if store.data().calls != 7 {
        return Err(Error::msg(
            "managed exports did not invoke the host seven times",
        ));
    }

    println!("canonical matrix PASS");
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn wasi_view_exposes_owned_state_without_changing_call_count() {
        let mut state = HostState {
            calls: 7,
            table: ResourceTable::new(),
            wasi: WasiCtx::builder().build(),
        };
        let expected_ctx = std::ptr::from_mut(&mut state.wasi);
        let expected_table = std::ptr::from_mut(&mut state.table);
        let view = WasiView::ctx(&mut state);
        assert_eq!(std::ptr::from_mut(view.ctx), expected_ctx);
        assert_eq!(std::ptr::from_mut(view.table), expected_table);
        assert_eq!(state.calls, 7);
    }
}
