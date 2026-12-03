use std::path::Path;
use wasmtime::{
    Config, Engine, Result,
    component::{Component, Linker, ResourceTable},
    error::Context,
};
use wasmtime_wasi::{WasiCtx, WasiCtxView, WasiView};

/// Adapter exposing explicitly constructed state to the WASI 0.3 host.
pub struct WasiHostState {
    pub table: ResourceTable,
    pub wasi: WasiCtx,
}

impl WasiHostState {
    pub fn new(wasi: WasiCtx) -> Self {
        Self {
            table: ResourceTable::new(),
            wasi,
        }
    }
}

impl WasiView for WasiHostState {
    fn ctx(&mut self) -> WasiCtxView<'_> {
        WasiCtxView {
            ctx: &mut self.wasi,
            table: &mut self.table,
        }
    }
}

/// An engine for NetWasm components: the Component Model with its async ABI, and exceptions.
pub fn engine() -> Result<Engine> {
    let mut configuration = Config::new();
    configuration.wasm_component_model(true);
    configuration.wasm_component_model_async(true);
    configuration.wasm_exceptions(true);
    Engine::new(&configuration)
}

pub fn load(engine: &Engine, path: &Path) -> Result<Component> {
    Component::from_file(engine, path).with_context(|| format!("failed to load {}", path.display()))
}

/// A linker with WASI 0.3. Its imports are async, so instances are created and called with
/// the `_async` APIs.
pub fn wasi_linker<T: WasiView + 'static>(engine: &Engine) -> Result<Linker<T>> {
    let mut linker = Linker::new(engine);
    wasmtime_wasi::p3::add_to_linker(&mut linker)?;
    Ok(linker)
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn wasi_view_exposes_the_owned_state() {
        let mut state = WasiHostState::new(WasiCtx::builder().build());
        let expected_ctx = std::ptr::from_mut(&mut state.wasi);
        let expected_table = std::ptr::from_mut(&mut state.table);
        let view = WasiView::ctx(&mut state);
        assert_eq!(std::ptr::from_mut(view.ctx), expected_ctx);
        assert_eq!(std::ptr::from_mut(view.table), expected_table);
    }

    #[test]
    fn the_engine_enables_component_model_async_and_the_linker_has_wasi() {
        let engine = engine().unwrap();
        wasi_linker::<WasiHostState>(&engine).unwrap();
        assert!(load(&engine, Path::new("missing.wasm")).is_err());
    }
}
