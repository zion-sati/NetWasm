use netwasm_wasmtime_scalar_host::{engine, load, wasi_linker};
use std::{env, path::PathBuf};
use wasmtime::{
    Error, Result, Store,
    component::{HasSelf, Resource, ResourceTable, bindgen},
    error::Context,
};
use wasmtime_wasi::{WasiCtx, WasiCtxView, WasiView};

pub struct HostCounter {
    value: u32,
}

bindgen!({
    path: "../../../../NetWasm.Compiler.Tests/Fixtures/resource-component.wit",
    world: "test-resource",
    exports: { default: async },
    with: {
        "netwasm:test-resource/host-handles.host-counter": HostCounter,
    },
    imports: { default: trappable },
});

use netwasm::test_resource::host_handles::{Host, HostHostCounter as HostCounterResource};

struct HostState {
    table: ResourceTable,
    wasi: WasiCtx,
    live: u32,
    drops: u32,
    borrows: u32,
    consumes: u32,
}

impl WasiView for HostState {
    fn ctx(&mut self) -> WasiCtxView<'_> {
        WasiCtxView {
            ctx: &mut self.wasi,
            table: &mut self.table,
        }
    }
}

impl HostCounterResource for HostState {
    fn new(&mut self, initial: u32) -> Result<Resource<HostCounter>> {
        self.live += 1;
        Ok(self.table.push(HostCounter { value: initial })?)
    }

    fn get(&mut self, counter: Resource<HostCounter>) -> Result<u32> {
        if counter.owned() {
            return Err(Error::msg("resource method received an owned handle"));
        }
        Ok(self.table.get(&counter)?.value)
    }

    fn add(&mut self, counter: Resource<HostCounter>, delta: u32) -> Result<()> {
        if counter.owned() {
            return Err(Error::msg("resource method received an owned handle"));
        }
        let value = self
            .table
            .get(&counter)?
            .value
            .checked_add(delta)
            .ok_or_else(|| Error::msg("counter overflow"))?;
        self.table.get_mut(&counter)?.value = value;
        Ok(())
    }

    fn drop(&mut self, counter: Resource<HostCounter>) -> Result<()> {
        if !counter.owned() {
            return Err(Error::msg("resource destructor received a borrowed handle"));
        }
        self.table.delete(counter)?;
        self.live -= 1;
        self.drops += 1;
        Ok(())
    }
}

impl Host for HostState {
    fn inspect(&mut self, counter: Resource<HostCounter>) -> Result<u32> {
        if counter.owned() {
            return Err(Error::msg("inspect received an owned handle"));
        }
        self.borrows += 1;
        Ok(self.table.get(&counter)?.value)
    }

    fn consume(&mut self, counter: Resource<HostCounter>) -> Result<u32> {
        if !counter.owned() {
            return Err(Error::msg("consume received a borrowed handle"));
        }
        let value = self.table.delete(counter)?.value;
        self.live -= 1;
        self.consumes += 1;
        Ok(value)
    }

    fn make(&mut self, initial: u32) -> Result<Resource<HostCounter>> {
        self.live += 1;
        Ok(self.table.push(HostCounter { value: initial })?)
    }
}

#[tokio::main(flavor = "current_thread")]
async fn main() -> Result<()> {
    let mut arguments = env::args_os().skip(1);
    let component_path = PathBuf::from(
        arguments
            .next()
            .ok_or_else(|| Error::msg("usage: netwasm-wasmtime-resource-host <component>"))?,
    );
    if arguments.next().is_some() {
        return Err(Error::msg("unexpected extra argument"));
    }

    let engine = engine()?;
    let component = load(&engine, &component_path)?;
    let mut linker = wasi_linker(&engine)?;
    netwasm::test_resource::host_handles::add_to_linker::<HostState, HasSelf<HostState>>(
        &mut linker,
        |state| state,
    )?;
    let mut store = Store::new(
        &engine,
        HostState {
            table: ResourceTable::new(),
            wasi: WasiCtx::builder().build(),
            live: 0,
            drops: 0,
            borrows: 0,
            consumes: 0,
        },
    );
    let bindings = TestResource::instantiate_async(&mut store, &component, &linker).await?;
    let handles = bindings.netwasm_test_resource_guest_handles();
    let counter = handles.counter();

    let first = counter
        .call_constructor(&mut store, 10).await
        .context("exported counter constructor failed")?;
    if counter
        .call_get(&mut store, first).await
        .context("exported counter get failed")?
        != 10
    {
        return Err(Error::msg("constructor/get result mismatch"));
    }
    counter
        .call_add(&mut store, first, 5).await
        .context("exported counter add failed")?;
    if counter
        .call_get(&mut store, first).await
        .context("exported counter second get failed")?
        != 15
        || handles
            .call_inspect(&mut store, first).await
            .context("exported counter inspect failed")?
            != 15
    {
        return Err(Error::msg("method/borrow result mismatch"));
    }
    first
        .resource_drop_async(&mut store).await
        .context("exported counter drop failed")?;

    let consumed = handles
        .call_make(&mut store, 20).await
        .context("exported make for consume failed")?;
    if handles
        .call_consume(&mut store, consumed).await
        .context("exported consume failed")?
        != 20
    {
        return Err(Error::msg("owned resource result mismatch"));
    }

    let dropped = handles
        .call_make(&mut store, 30).await
        .context("exported make for drop failed")?;
    if handles
        .call_inspect(&mut store, dropped).await
        .context("exported made-resource inspect failed")?
        != 30
    {
        return Err(Error::msg("made resource borrow mismatch"));
    }
    dropped
        .resource_drop_async(&mut store).await
        .context("exported made-resource drop failed")?;

    if handles
        .call_guest_resource_live(&mut store).await
        .context("guest resource live-count probe failed")?
        != 0
        || handles
            .call_guest_resource_disposed(&mut store).await
            .context("guest resource disposed-count probe failed")?
            != 3
    {
        return Err(Error::msg("guest resource lifetime accounting mismatch"));
    }

    if handles
        .call_exercise_host(&mut store, 40).await
        .context("managed imported-resource exercise failed")?
        != 15
    {
        return Err(Error::msg("managed imported-resource exercise mismatch"));
    }

    let state = store.data();
    if state.live != 0 || state.drops != 1 || state.consumes != 1 || state.borrows != 1 {
        return Err(Error::msg(format!(
            "resource accounting mismatch: live={}, drops={}, consumes={}, borrows={}",
            state.live, state.drops, state.consumes, state.borrows,
        )));
    }

    println!("resource component PASS");
    Ok(())
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn wasi_view_preserves_application_resources_and_accounting() {
        let mut state = HostState {
            table: ResourceTable::new(),
            wasi: WasiCtx::builder().build(),
            live: 1,
            drops: 2,
            borrows: 3,
            consumes: 4,
        };
        let counter = state.table.push(HostCounter { value: 19 }).unwrap();
        let expected_ctx = std::ptr::from_mut(&mut state.wasi);
        let expected_table = std::ptr::from_mut(&mut state.table);
        let view = WasiView::ctx(&mut state);
        assert_eq!(std::ptr::from_mut(view.ctx), expected_ctx);
        assert_eq!(std::ptr::from_mut(view.table), expected_table);
        assert_eq!(state.table.get(&counter).unwrap().value, 19);
        assert_eq!(
            (state.live, state.drops, state.borrows, state.consumes),
            (1, 2, 3, 4)
        );
    }
}
