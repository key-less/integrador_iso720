import { Link, Navigate, Route, Routes } from 'react-router-dom';
import { PERMISOS, useAuth } from './auth/AuthContext';
import { RutaProtegida } from './auth/RutaProtegida';
import { Layout } from './componentes/Layout';
import { Catalogo } from './paginas/Catalogo';
import { Factura } from './paginas/Factura';
import { Facturas } from './paginas/Facturas';
import { Login } from './paginas/Login';
import { NuevaVenta } from './paginas/NuevaVenta';
import { NuevoCliente } from './paginas/NuevoCliente';
import { NuevoProducto } from './paginas/NuevoProducto';
import { ProductoDetalle } from './paginas/ProductoDetalle';
import { Sso } from './paginas/Sso';
import { VentaDetalle } from './paginas/VentaDetalle';
import { Ventas } from './paginas/Ventas';
import { CarritoProvider } from './ventas/CarritoContext';

function NoEncontrada() {
  return (
    <section className="pagina" aria-labelledby="titulo-404">
      <h1 id="titulo-404">Página no encontrada</h1>
      <p>
        La dirección no corresponde a ninguna pantalla. <Link to="/catalogo">Volver al catálogo</Link>.
      </p>
    </section>
  );
}

/**
 * Rutas de la aplicación. El enrutador (BrowserRouter o MemoryRouter en las pruebas) y el AuthProvider
 * los pone quien monta el componente, para poder probar las rutas con una URL inicial cualquiera.
 */
export function App() {
  const { usuario } = useAuth();

  return (
    // key = usuario: al cerrar sesión (o al entrar otro usuario) el carrito y las facturas recientes se descartan.
    <CarritoProvider key={usuario?.id ?? 'anonimo'}>
      <Routes>
        <Route path="/login" element={<Login />} />
        <Route path="/entrar" element={<Login />} />
        <Route path="/sso" element={<Sso />} />
        <Route element={<RutaProtegida />}>
          <Route element={<Layout />}>
            <Route index element={<Navigate to="/catalogo" replace />} />
            <Route
              path="/catalogo"
              element={
                <RutaProtegida permisos={[PERMISOS.productosVer]}>
                  <Catalogo />
                </RutaProtegida>
              }
            />
            <Route
              path="/productos/nuevo"
              element={
                <RutaProtegida permisos={[PERMISOS.productosCrear, PERMISOS.categoriasVer]}>
                  <NuevoProducto />
                </RutaProtegida>
              }
            />
            <Route
              path="/clientes/nuevo"
              element={
                <RutaProtegida permisos={[PERMISOS.clientesCrear]}>
                  <NuevoCliente />
                </RutaProtegida>
              }
            />
            <Route
              path="/productos/:id"
              element={
                <RutaProtegida permisos={[PERMISOS.productosVer]}>
                  <ProductoDetalle />
                </RutaProtegida>
              }
            />
            <Route
              path="/ventas/nueva"
              element={
                <RutaProtegida permisos={[PERMISOS.ventasCrear]}>
                  <NuevaVenta />
                </RutaProtegida>
              }
            />
            <Route
              path="/ventas"
              element={
                <RutaProtegida permisos={[PERMISOS.ventasVerPropias]}>
                  <Ventas />
                </RutaProtegida>
              }
            />
            <Route
              path="/ventas/:id"
              element={
                <RutaProtegida permisos={[PERMISOS.ventasVerPropias]}>
                  <VentaDetalle />
                </RutaProtegida>
              }
            />
            <Route
              path="/facturas"
              element={
                <RutaProtegida permisos={[PERMISOS.facturacionVer]}>
                  <Facturas />
                </RutaProtegida>
              }
            />
            <Route
              path="/facturas/:id"
              element={
                <RutaProtegida permisos={[PERMISOS.facturacionVer]}>
                  <Factura />
                </RutaProtegida>
              }
            />
            <Route path="*" element={<NoEncontrada />} />
          </Route>
        </Route>
      </Routes>
    </CarritoProvider>
  );
}
